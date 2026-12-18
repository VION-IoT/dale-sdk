using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.Extensions.Logging;
using Vion.Dale.Sdk.Core;
using Vion.Dale.Sdk.Modbus.Core.Conversion;
using Vion.Dale.Sdk.Modbus.Core.Diagnostics;
using Vion.Dale.Sdk.Modbus.Core.Exceptions;
using Vion.Dale.Sdk.Modbus.Rtu;

namespace Vion.Examples.ModbusRtu.LogicBlocks
{
    /// <summary>
    ///     An interactive Modbus RTU client for working out what a device or a service provider actually
    ///     speaks: bind it to a Modbus RTU contract, read a range of registers or coils, and reinterpret the
    ///     same bytes under different field types and byte/word orders until the numbers make sense. Then
    ///     write values back the same way.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Addresses are <b>protocol (base-0)</b> addresses throughout — the number that goes on the wire.
    ///         Documentation written in the PLC/Modicon convention (40001, 30001, …) is one-based and names the
    ///         area in its leading digit, so holding register 40001 is address 0 here and input register 30007
    ///         is address 6.
    ///     </para>
    ///     <para>
    ///         Range reads go over the wire as a raw read and are decoded locally, so the hex, unsigned,
    ///         signed and interpreted columns of one result always describe the very same bytes. Flipping the
    ///         byte or word order re-decodes on the next read rather than changing what was asked of the
    ///         device.
    ///     </para>
    ///     <para>
    ///         There is deliberately no polling. Every Modbus RTU binding in the runtime shares one handler
    ///         queue and one pending-request limit, so a debug client that read on its own would delay the
    ///         production blocks' requests and use up their share of that limit: a request goes out only when
    ///         "Read now" or "Write now" is pressed, and a press while a request of that kind is still pending
    ///         is refused rather than queued behind it.
    ///     </para>
    /// </remarks>
    [LogicBlock(Name = "Modbus RTU Debug Client",
                Icon = "search-line",
                Groups = new[]
                         {
                             PropertyGroup.Configuration,
                             ReadGroup,
                             WriteGroup,
                         })]
    public class ModbusRtuDebugClient : LogicBlockBase
    {
        private const string ReadGroup = "read";

        private const string WriteGroup = "write";

        /// <summary>Modbus caps a single register read at 125 registers and a bit read at 2000 bits.</summary>
        private const int MaxRegistersPerRead = 125;

        private const int MaxBitsPerRead = 2000;

        /// <summary>FC16 carries at most 123 registers per request.</summary>
        private const int MaxRegistersPerWrite = 123;

        // A disabled binding drops a request without calling either callback, so it is refused here: sent, it
        // would leave the pending guard set for good and the press would show nothing.
        private const string BindingDisabled = "The Modbus binding is disabled, so nothing was sent.";

        private readonly IModbusDataConverter _converter;

        private readonly ILogger _logger;

        private bool _readPending;

        private bool _writePending;

        // ── Contract ──────────────────────────────────────────────────────────────

        [ServiceProviderContractBinding(Identifier = "Modbus", DefaultName = "Modbus RTU Debug Client")]
        public IModbusRtu Modbus { get; set; } = null!;

        // ── Configuration ─────────────────────────────────────────────────────────

        // A plain property: an RTU binding has no connection settings value to carry it, and the unit id is
        // the only thing in a request that says which device behind the provider it is for.
        [ServiceProperty(Title = "Unit id", Minimum = 0, Maximum = 255, Description = "The unit (slave) identifier every request carries.")]
        [Presentation(Group = PropertyGroup.Configuration, Order = 10)]
        public int UnitId { get; set; } = 1;

        // ── Read ──────────────────────────────────────────────────────────────────

        [ServiceProperty(Title = "Read function")]
        [Presentation(DisplayName = "Read function", Group = ReadGroup, Order = 10)]
        public ReadFunction ReadFunction { get; set; } = ReadFunction.HoldingRegisters;

        [ServiceProperty(Title = "Start address", Minimum = 0, Maximum = 65535, Description = "Protocol (base-0) address of the first register or bit.")]
        [Presentation(Group = ReadGroup, Order = 20)]
        public int Address { get; set; }

        [ServiceProperty(Title = "Quantity", Minimum = 1, Maximum = 2000, Description = "Registers or bits to read. Modbus allows at most 125 registers or 2000 bits per request.")]
        [Presentation(Group = ReadGroup, Order = 30)]
        public int Quantity { get; set; } = 10;

        [ServiceProperty(Title = "Field type", Description = "How to interpret the registers on top of the raw per-register columns.")]
        [Presentation(DisplayName = "Field type", Group = ReadGroup, Order = 40, VisibleWhen = "ReadFunction in ['HoldingRegisters','InputRegisters']")]
        public RegisterFieldType ReadFieldType { get; set; } = RegisterFieldType.Float32;

        [ServiceProperty(Title = "Byte order", Description = "Order of the two bytes inside each register. Modbus standard is MSB first.")]
        [Presentation(DisplayName = "Byte order",
                      Group = ReadGroup,
                      Order = 50,
                      VisibleWhen =
                          "ReadFunction in ['HoldingRegisters','InputRegisters'] && ReadFieldType in ['UInt16','Int16','UInt32','Int32','Float32','UInt64','Int64','Float64']")]
        public ByteOrder ReadByteOrder { get; set; } = ByteOrder.MsbToLsb;

        [ServiceProperty(Title = "Word order (32 bit)", Description = "Which register holds the most significant word of a 32-bit value.")]
        [Presentation(DisplayName = "Word order (32 bit)",
                      Group = ReadGroup,
                      Order = 60,
                      VisibleWhen = "ReadFunction in ['HoldingRegisters','InputRegisters'] && ReadFieldType in ['UInt32','Int32','Float32']")]
        public WordOrder32 ReadWordOrder32 { get; set; } = WordOrder32.MswToLsw;

        [ServiceProperty(Title = "Word order (64 bit)", Description = "Register order of a 64-bit value, including the two mid-endian permutations.")]
        [Presentation(DisplayName = "Word order (64 bit)",
                      Group = ReadGroup,
                      Order = 70,
                      VisibleWhen = "ReadFunction in ['HoldingRegisters','InputRegisters'] && ReadFieldType in ['UInt64','Int64','Float64']")]
        public WordOrder64 ReadWordOrder64 { get; set; } = WordOrder64.ABCD;

        [ServiceProperty(Title = "Text encoding")]
        [Presentation(DisplayName = "Text encoding",
                      Group = ReadGroup,
                      Order = 80,
                      VisibleWhen = "ReadFunction in ['HoldingRegisters','InputRegisters'] && ReadFieldType == 'String'")]
        public TextEncoding ReadTextEncoding { get; set; } = TextEncoding.Ascii;

        [ServiceProperty(Title = "Read now", Description = "Issues one read on the bound contract. Nothing is read unless you press this.")]
        [Presentation(Group = ReadGroup, Order = 90, UiHint = UiHints.Trigger)]
        public bool ReadOnce
        {
            get => false;

            set
            {
                if (value)
                {
                    ExecuteRead();
                }
            }
        }

        // A result table is state, not a time series — declaring it a measuring point would push a
        // 125-row array into the charting pipeline on every read, and VisibleWhen is not evaluated for
        // measuring points, so the irrelevant table could not hide itself either.
        [ServiceProperty(Title = "Registers", Description = "One row per register: raw hex, both 16-bit readings, and the decoded value where a field starts.")]
        [Presentation(DisplayName = "Registers", Group = ReadGroup, Order = 100, VisibleWhen = "ReadFunction in ['HoldingRegisters','InputRegisters']")]
        public ImmutableArray<RegisterRow> Registers { get; private set; } = ImmutableArray<RegisterRow>.Empty;

        [ServiceProperty(Title = "Bits", Description = "One row per coil or discrete input.")]
        [Presentation(DisplayName = "Bits", Group = ReadGroup, Order = 110, VisibleWhen = "ReadFunction in ['Coils','DiscreteInputs']")]
        public ImmutableArray<BitRow> Bits { get; private set; } = ImmutableArray<BitRow>.Empty;

        [ServiceProperty(Title = "Last read")]
        [Presentation(Group = ReadGroup, Order = 120)]
        public string LastReadInfo { get; private set; } = string.Empty;

        [ServiceProperty(Title = "Last read error")]
        [Presentation(Group = ReadGroup, Order = 130)]
        public string LastReadError { get; private set; } = string.Empty;

        // ── Write ─────────────────────────────────────────────────────────────────

        [ServiceProperty(Title = "Write function")]
        [Presentation(DisplayName = "Write function", Group = WriteGroup, Order = 10)]
        public WriteFunction WriteFunction { get; set; } = WriteFunction.SingleRegister;

        [ServiceProperty(Title = "Write address", Minimum = 0, Maximum = 65535, Description = "Protocol (base-0) address of the first register or coil to write.")]
        [Presentation(Group = WriteGroup, Order = 20)]
        public int WriteAddress { get; set; }

        [ServiceProperty(Title = "Field type", Description = "How to encode the value across the registers.")]
        [Presentation(DisplayName = "Field type", Group = WriteGroup, Order = 30, VisibleWhen = "WriteFunction == 'MultipleRegisters'")]
        public RegisterFieldType WriteFieldType { get; set; } = RegisterFieldType.Float32;

        [ServiceProperty(Title = "Byte order")]
        [Presentation(DisplayName = "Byte order",
                      Group = WriteGroup,
                      Order = 40,
                      VisibleWhen =
                          "WriteFunction == 'SingleRegister' || (WriteFunction == 'MultipleRegisters' && WriteFieldType in ['UInt16','Int16','UInt32','Int32','Float32','UInt64','Int64','Float64'])")]
        public ByteOrder WriteByteOrder { get; set; } = ByteOrder.MsbToLsb;

        [ServiceProperty(Title = "Word order (32 bit)")]
        [Presentation(DisplayName = "Word order (32 bit)",
                      Group = WriteGroup,
                      Order = 50,
                      VisibleWhen = "WriteFunction == 'MultipleRegisters' && WriteFieldType in ['UInt32','Int32','Float32']")]
        public WordOrder32 WriteWordOrder32 { get; set; } = WordOrder32.MswToLsw;

        [ServiceProperty(Title = "Word order (64 bit)")]
        [Presentation(DisplayName = "Word order (64 bit)",
                      Group = WriteGroup,
                      Order = 60,
                      VisibleWhen = "WriteFunction == 'MultipleRegisters' && WriteFieldType in ['UInt64','Int64','Float64']")]
        public WordOrder64 WriteWordOrder64 { get; set; } = WordOrder64.ABCD;

        [ServiceProperty(Title = "Text encoding")]
        [Presentation(DisplayName = "Text encoding", Group = WriteGroup, Order = 70, VisibleWhen = "WriteFunction == 'MultipleRegisters' && WriteFieldType == 'String'")]
        public TextEncoding WriteTextEncoding { get; set; } = TextEncoding.Ascii;

        [ServiceProperty(Title = "Value",
                         Description =
                             "Coils take true/false (comma-separated for FC15). Registers take a number, 0x-prefixed hex for FC6, or a comma-separated list for FC16. A String field takes the text itself.")]
        [Presentation(Group = WriteGroup, Order = 80)]
        public string WriteValue { get; set; } = string.Empty;

        [ServiceProperty(Title = "Write now")]
        [Presentation(Group = WriteGroup, Order = 90, UiHint = UiHints.Trigger)]
        public bool WriteOnce
        {
            get => false;

            set
            {
                if (value)
                {
                    ExecuteWrite();
                }
            }
        }

        [ServiceProperty(Title = "Last write")]
        [Presentation(Group = WriteGroup, Order = 100)]
        public string LastWriteInfo { get; private set; } = string.Empty;

        [ServiceProperty(Title = "Last write error")]
        [Presentation(Group = WriteGroup, Order = 110)]
        public string LastWriteError { get; private set; } = string.Empty;

        public ModbusRtuDebugClient(IModbusDataConverter converter, ILogger logger) : base(logger)
        {
            _converter = converter;
            _logger = logger;
        }

        protected override void Ready()
        {
            Modbus.IsEnabled = true;
        }

        // ── Reading ───────────────────────────────────────────────────────────────

        private void ExecuteRead()
        {
            // Every RTU binding shares the handler's queue and pending-request limit, so a second press must not
            // add a request behind one that has not come back yet.
            if (_readPending)
            {
                LastReadError = "A read is already pending; its answer will replace these results.";

                return;
            }

            var function = ReadFunction;
            var address = Address;
            var quantity = Quantity;
            var isBitRead = function is ReadFunction.Coils or ReadFunction.DiscreteInputs;
            var limit = isBitRead ? MaxBitsPerRead : MaxRegistersPerRead;

            if (quantity < 1 || quantity > limit)
            {
                LastReadError = $"Quantity must be between 1 and {limit} for this function.";

                return;
            }

            if (address + quantity > ushort.MaxValue + 1)
            {
                LastReadError = "Start address plus quantity exceeds the Modbus address space.";

                return;
            }

            if (!Modbus.IsEnabled)
            {
                LastReadError = BindingDisabled;

                return;
            }

            _readPending = true;

            void OnError(Exception ex, ModbusReceipt receipt)
            {
                _readPending = false;
                LastReadError = $"{receipt.Outcome}: {Describe(ex)}";
                _logger.LogDebug(ex, "Modbus RTU debug client read failed");
            }

            void OnBits(bool[] values, ModbusReceipt receipt)
            {
                _readPending = false;
                Bits = values.Select((value, index) => new BitRow(address + index, value)).ToImmutableArray();
                Registers = ImmutableArray<RegisterRow>.Empty;
                CompleteRead(function, address, quantity, receipt);
            }

            void OnRegisters(byte[] bytes, ModbusReceipt receipt)
            {
                _readPending = false;

                // A raw read is handed over as the provider sent it, and the receipt classifies the exchange, not
                // the payload — so a provider that answers with the wrong length still arrives as a success.
                if (bytes.Length != quantity * 2)
                {
                    LastReadError = $"The provider reported {receipt.Outcome} but returned {bytes.Length} bytes; a quantity of {quantity} needs " +
                                    $"{quantity * 2}, so the rows were not updated.";

                    return;
                }

                try
                {
                    Registers = BuildRegisterRows(bytes, address, quantity);
                    Bits = ImmutableArray<BitRow>.Empty;
                    CompleteRead(function, address, quantity, receipt);
                }
                catch (Exception ex)
                {
                    // Decoding is local, so a failure here is a bad field-type/quantity combination rather
                    // than a communication problem — report it as a read error all the same.
                    LastReadError = Describe(ex);
                    _logger.LogDebug(ex, "Modbus RTU debug client could not decode the response");
                }
            }

            switch (function)
            {
                case ReadFunction.Coils:
                    Modbus.ReadCoils(UnitId,
                                     (ushort)address,
                                     (ushort)quantity,
                                     this,
                                     OnBits,
                                     OnError);

                    break;
                case ReadFunction.DiscreteInputs:
                    Modbus.ReadDiscreteInputs(UnitId,
                                              (ushort)address,
                                              (ushort)quantity,
                                              this,
                                              OnBits,
                                              OnError);

                    break;
                case ReadFunction.HoldingRegisters:
                    Modbus.ReadHoldingRegistersRaw(UnitId,
                                                   (ushort)address,
                                                   (ushort)quantity,
                                                   this,
                                                   OnRegisters,
                                                   OnError);

                    break;
                default:
                    Modbus.ReadInputRegistersRaw(UnitId,
                                                 (ushort)address,
                                                 (ushort)quantity,
                                                 this,
                                                 OnRegisters,
                                                 OnError);

                    break;
            }
        }

        // The receipt's outcome and wire time are what a hand-run read wants on screen: the outcome says whether
        // the device answered, and RoundTrip excludes the wait in the handler queue every RTU binding shares.
        private void CompleteRead(ReadFunction function, int address, int quantity, ModbusReceipt receipt)
        {
            LastReadError = string.Empty;
            LastReadInfo = $"{FunctionCode(function)} @ {address} x {quantity} — {receipt.Outcome}, {receipt.RoundTrip.TotalMilliseconds:F1} ms";
        }

        /// <summary>
        ///     Turns one raw response into table rows. The per-register columns always show the wire bytes as
        ///     they arrived; the interpreted column is filled only on rows where a field of the configured
        ///     type starts and fully fits inside the response.
        /// </summary>
        private ImmutableArray<RegisterRow> BuildRegisterRows(byte[] bytes, int address, int quantity)
        {
            var rows = ImmutableArray.CreateBuilder<RegisterRow>(quantity);
            var registersPerValue = RegistersPerValue(ReadFieldType, quantity);

            for (var i = 0; i < quantity; i++)
            {
                var offset = i * 2;
                var high = bytes[offset];
                var low = bytes[offset + 1];
                var unsigned = (ushort)((high << 8) | low);

                var interpreted = string.Empty;

                if (ReadFieldType == RegisterFieldType.String)
                {
                    // A string spans the whole response, so it belongs on the first row only.
                    if (i == 0)
                    {
                        interpreted = _converter.ConvertBytesToString(new Memory<byte>(bytes), ReadTextEncoding);
                    }
                }
                else if (registersPerValue > 0 && i % registersPerValue == 0 && i + registersPerValue <= quantity)
                {
                    var value = DecodeScalar(bytes,
                                             offset,
                                             ReadFieldType,
                                             ReadByteOrder,
                                             ReadWordOrder32,
                                             ReadWordOrder64);
                    interpreted = Format(value);
                }

                rows.Add(new RegisterRow(address + i, $"{high:X2} {low:X2}", unsigned, (short)unsigned, interpreted));
            }

            return rows.ToImmutable();
        }

        /// <summary>
        ///     Decodes one value out of a raw response, applying the same conversion steps in the same order
        ///     as the SDK's typed reads: byte swap, then word swap, then reinterpret.
        /// </summary>
        private object DecodeScalar(byte[] source,
                                    int byteOffset,
                                    RegisterFieldType fieldType,
                                    ByteOrder byteOrder,
                                    WordOrder32 wordOrder32,
                                    WordOrder64 wordOrder64)
        {
            var length = RegistersPerValue(fieldType, 0) * 2;

            if (length == 0 || byteOffset + length > source.Length)
            {
                throw new InvalidOperationException($"The response is too short to decode a {fieldType} value at byte offset {byteOffset}.");
            }

            var slice = new byte[length];
            Array.Copy(source, byteOffset, slice, 0, length);
            var memory = new Memory<byte>(slice);

            _converter.SwapBytes(memory, byteOrder);

            switch (length)
            {
                case 4:
                    _converter.SwapWords(memory, wordOrder32);

                    break;
                case 8:
                    _converter.SwapWords(memory, wordOrder64);

                    break;
            }

            return fieldType switch
            {
                RegisterFieldType.UInt16 => _converter.CastFromBytes<ushort>(memory)[0],
                RegisterFieldType.Int16 => _converter.CastFromBytes<short>(memory)[0],
                RegisterFieldType.UInt32 => _converter.CastFromBytes<uint>(memory)[0],
                RegisterFieldType.Int32 => _converter.CastFromBytes<int>(memory)[0],
                RegisterFieldType.Float32 => _converter.CastFromBytes<float>(memory)[0],
                RegisterFieldType.UInt64 => _converter.CastFromBytes<ulong>(memory)[0],
                RegisterFieldType.Int64 => _converter.CastFromBytes<long>(memory)[0],
                RegisterFieldType.Float64 => _converter.CastFromBytes<double>(memory)[0],
                _ => throw new InvalidOperationException($"{fieldType} cannot be decoded as a scalar."),
            };
        }

        // ── Writing ───────────────────────────────────────────────────────────────

        private void ExecuteWrite()
        {
            // The same shared queue and pending-request limit as a read: one write at a time.
            if (_writePending)
            {
                LastWriteError = "A write is already pending; press again once its outcome is shown.";

                return;
            }

            if (!Modbus.IsEnabled)
            {
                LastWriteError = BindingDisabled;

                return;
            }

            var function = WriteFunction;
            var address = (ushort)WriteAddress;

            void OnSuccess(ModbusReceipt receipt)
            {
                _writePending = false;
                LastWriteError = string.Empty;
                LastWriteInfo = $"{WriteFunctionCode(function)} @ {address} — {receipt.Outcome}, {receipt.RoundTrip.TotalMilliseconds:F1} ms";
            }

            void OnError(Exception ex, ModbusReceipt receipt)
            {
                _writePending = false;
                LastWriteError = $"{receipt.Outcome}: {Describe(ex)}";
                _logger.LogDebug(ex, "Modbus RTU debug client write failed");
            }

            // Set before the call, not after: a request the SDK refuses still answers through the dispatcher, so
            // its callback clears the guard. Anything this block throws before the SDK takes the request has no
            // callback coming, so the catch below clears it.
            _writePending = true;

            try
            {
                switch (WriteFunction)
                {
                    case WriteFunction.SingleCoil:
                        Modbus.WriteSingleCoil(UnitId,
                                               address,
                                               ParseBool(WriteValue),
                                               this,
                                               OnSuccess,
                                               OnError);

                        break;
                    case WriteFunction.MultipleCoils:
                        var coils = SplitValues(WriteValue).Select(ParseBool).ToArray();
                        EnsureWithinAddressSpace(address, coils.Length);
                        Modbus.WriteMultipleCoils(UnitId,
                                                  address,
                                                  coils,
                                                  this,
                                                  OnSuccess,
                                                  OnError);

                        break;
                    case WriteFunction.SingleRegister:
                        WriteSingleRegister(address, OnSuccess, OnError);

                        break;
                    default:
                        WriteMultipleRegisters(address, OnSuccess, OnError);

                        break;
                }
            }
            catch (Exception ex)
            {
                // Parsing, encoding and the range checks happen before anything is sent, so a value they refuse
                // never reaches the device. Every exception is caught, not only the parse ones: an escaped one
                // would show nothing and leave the guard set for good. A number too large for its field type,
                // for one, throws OverflowException, not FormatException.
                _writePending = false;
                LastWriteError = ex.Message;
            }
        }

        // The SDK's validator checks a write's quantity but not where its range ends, so a write running past
        // the last address is refused here before sending, the way a read is.
        private static void EnsureWithinAddressSpace(int address, int count)
        {
            if (address + count > ushort.MaxValue + 1)
            {
                throw new InvalidOperationException("Write address plus the number of registers or coils written exceeds the Modbus address space.");
            }
        }

        private void WriteSingleRegister(ushort address, Action<ModbusReceipt> onSuccess, Action<Exception, ModbusReceipt> onError)
        {
            var raw = ParseRegisterWord(WriteValue);

            if (raw < 0)
            {
                Modbus.WriteSingleHoldingRegister(UnitId,
                                                  address,
                                                  (short)raw,
                                                  this,
                                                  onSuccess,
                                                  onError,
                                                  WriteByteOrder);
            }
            else
            {
                Modbus.WriteSingleHoldingRegister(UnitId,
                                                  address,
                                                  (ushort)raw,
                                                  this,
                                                  onSuccess,
                                                  onError,
                                                  WriteByteOrder);
            }
        }

        private void WriteMultipleRegisters(ushort address, Action<ModbusReceipt> onSuccess, Action<Exception, ModbusReceipt> onError)
        {
            if (WriteFieldType == RegisterFieldType.String)
            {
                // Encoded here only to count the registers; the SDK encodes the text again for the request.
                EnsureWithinAddressSpace(address, (_converter.ConvertStringToBytes(WriteValue, WriteTextEncoding).Length + 1) / 2);
                Modbus.WriteMultipleHoldingRegistersAsString(UnitId,
                                                             address,
                                                             WriteValue,
                                                             this,
                                                             onSuccess,
                                                             onError,
                                                             WriteTextEncoding);

                return;
            }

            var parts = SplitValues(WriteValue);
            var registersPerValue = RegistersPerValue(WriteFieldType, 0);

            if (registersPerValue == 0)
            {
                throw new InvalidOperationException("Choose a field type before writing multiple registers.");
            }

            if (parts.Count * registersPerValue > MaxRegistersPerWrite)
            {
                throw new InvalidOperationException($"A single FC16 request carries at most {MaxRegistersPerWrite} registers.");
            }

            EnsureWithinAddressSpace(address, parts.Count * registersPerValue);

            switch (WriteFieldType)
            {
                case RegisterFieldType.UInt16:
                    Modbus.WriteMultipleHoldingRegistersAsUShort(UnitId,
                                                                 address,
                                                                 parts.Select(ParseUInt16).ToArray(),
                                                                 this,
                                                                 onSuccess,
                                                                 onError,
                                                                 WriteByteOrder);

                    break;
                case RegisterFieldType.Int16:
                    Modbus.WriteMultipleHoldingRegistersAsShort(UnitId,
                                                                address,
                                                                parts.Select(ParseInt16).ToArray(),
                                                                this,
                                                                onSuccess,
                                                                onError,
                                                                WriteByteOrder);

                    break;
                case RegisterFieldType.UInt32:
                    Modbus.WriteMultipleHoldingRegistersAsUInt(UnitId,
                                                               address,
                                                               parts.Select(ParseUInt32).ToArray(),
                                                               this,
                                                               onSuccess,
                                                               onError,
                                                               WriteByteOrder,
                                                               WriteWordOrder32);

                    break;
                case RegisterFieldType.Int32:
                    Modbus.WriteMultipleHoldingRegistersAsInt(UnitId,
                                                              address,
                                                              parts.Select(ParseInt32).ToArray(),
                                                              this,
                                                              onSuccess,
                                                              onError,
                                                              WriteByteOrder,
                                                              WriteWordOrder32);

                    break;
                case RegisterFieldType.Float32:
                    Modbus.WriteMultipleHoldingRegistersAsFloat(UnitId,
                                                                address,
                                                                parts.Select(ParseSingle).ToArray(),
                                                                this,
                                                                onSuccess,
                                                                onError,
                                                                WriteByteOrder,
                                                                WriteWordOrder32);

                    break;
                case RegisterFieldType.UInt64:
                    Modbus.WriteMultipleHoldingRegistersAsULong(UnitId,
                                                                address,
                                                                parts.Select(ParseUInt64).ToArray(),
                                                                this,
                                                                onSuccess,
                                                                onError,
                                                                WriteByteOrder,
                                                                WriteWordOrder64);

                    break;
                case RegisterFieldType.Int64:
                    Modbus.WriteMultipleHoldingRegistersAsLong(UnitId,
                                                               address,
                                                               parts.Select(ParseInt64).ToArray(),
                                                               this,
                                                               onSuccess,
                                                               onError,
                                                               WriteByteOrder,
                                                               WriteWordOrder64);

                    break;
                default:
                    Modbus.WriteMultipleHoldingRegistersAsDouble(UnitId,
                                                                 address,
                                                                 parts.Select(ParseDouble).ToArray(),
                                                                 this,
                                                                 onSuccess,
                                                                 onError,
                                                                 WriteByteOrder,
                                                                 WriteWordOrder64);

                    break;
            }
        }

        // ── Shared helpers ────────────────────────────────────────────────────────

        /// <summary>
        ///     Names what went wrong the way a Modbus tool should: a protocol exception shows its code, a
        ///     timeout says so, everything else falls back to the message.
        /// </summary>
        private static string Describe(Exception ex)
        {
            return ex switch
            {
                ModbusException modbus => $"{modbus.ExceptionCode} (0x{(byte)modbus.ExceptionCode:X2}): {modbus.Message}",
                OperationTimeoutException => "Timeout — no response within the operation timeout.",
                OperationCanceledException => "Canceled before the response arrived.",
                _ => ex.Message,
            };
        }

        private static string FunctionCode(ReadFunction function)
        {
            return function switch
            {
                ReadFunction.Coils => "FC1",
                ReadFunction.DiscreteInputs => "FC2",
                ReadFunction.HoldingRegisters => "FC3",
                _ => "FC4",
            };
        }

        private static string WriteFunctionCode(WriteFunction function)
        {
            return function switch
            {
                WriteFunction.SingleCoil => "FC5",
                WriteFunction.MultipleCoils => "FC15",
                WriteFunction.SingleRegister => "FC6",
                _ => "FC16",
            };
        }

        /// <summary>
        ///     Registers occupied by one value. <paramref name="quantity" /> is only used for
        ///     <see cref="RegisterFieldType.String" />, which spans the whole response.
        /// </summary>
        private static int RegistersPerValue(RegisterFieldType fieldType, int quantity)
        {
            return fieldType switch
            {
                RegisterFieldType.UInt16 or RegisterFieldType.Int16 => 1,
                RegisterFieldType.UInt32 or RegisterFieldType.Int32 or RegisterFieldType.Float32 => 2,
                RegisterFieldType.UInt64 or RegisterFieldType.Int64 or RegisterFieldType.Float64 => 4,
                RegisterFieldType.String => quantity,
                _ => 0,
            };
        }

        private static string Format(object value)
        {
            return value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString() ?? string.Empty;
        }

        private static IReadOnlyList<string> SplitValues(string value)
        {
            var parts = value.Split(',').Select(part => part.Trim()).Where(part => part.Length > 0).ToList();

            if (parts.Count == 0)
            {
                throw new FormatException("Enter at least one value.");
            }

            return parts;
        }

        private static bool ParseBool(string value)
        {
            return value.Trim().ToLowerInvariant() switch
            {
                "1" or "true" or "on" or "yes" => true,
                "0" or "false" or "off" or "no" => false,
                _ => throw new FormatException($"'{value}' is not a coil value — use true/false, 1/0, on/off."),
            };
        }

        /// <summary>
        ///     Parses an FC6 register value, accepting either a signed or an unsigned reading of the same
        ///     16 bits, plus <c>0x</c> hex. Returns a negative number when the value was written as signed.
        /// </summary>
        private static int ParseRegisterWord(string value)
        {
            var trimmed = value.Trim();

            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                // Parsed wide and range-checked like the decimal form below: an int parse alone would let
                // 0x12345 through, and the (ushort) cast at the call would write 0x2345 and report success.
                var hex = long.Parse(trimmed.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

                if (hex is < 0 or > ushort.MaxValue)
                {
                    throw new FormatException($"0x{hex:X} does not fit in a 16-bit register (0x0..0xFFFF).");
                }

                return (int)hex;
            }

            var parsed = int.Parse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture);

            if (parsed is < short.MinValue or > ushort.MaxValue)
            {
                throw new FormatException($"{parsed} does not fit in a 16-bit register ({short.MinValue}..{ushort.MaxValue}).");
            }

            return parsed;
        }

        private static ushort ParseUInt16(string value)
        {
            return ushort.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static short ParseInt16(string value)
        {
            return short.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static uint ParseUInt32(string value)
        {
            return uint.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static int ParseInt32(string value)
        {
            return int.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static ulong ParseUInt64(string value)
        {
            return ulong.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static long ParseInt64(string value)
        {
            return long.Parse(Normalize(value, out var hex), hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static float ParseSingle(string value)
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static double ParseDouble(string value)
        {
            return double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Normalize(string value, out bool hex)
        {
            var trimmed = value.Trim();
            hex = trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase);

            return hex ? trimmed.Substring(2) : trimmed;
        }
    }

    /// <summary>
    ///     One register of a range read. The first three columns are the bytes exactly as they arrived; the
    ///     last is the decoded value where a field of the configured type begins.
    /// </summary>
    public readonly record struct RegisterRow(
        [StructField(Title = "Address", Description = "Protocol (base-0) register address.")]
        int Address,
        [StructField(Title = "Hex", Description = "The two register bytes in wire order.")]
        string Hex,
        [StructField(Title = "UInt16", Description = "The register read as an unsigned 16-bit integer.")]
        int Unsigned,
        [StructField(Title = "Int16", Description = "The register read as a signed 16-bit integer.")]
        int Signed,
        [StructField(Title = "Interpreted", Description = "The configured field type decoded from this register onwards; blank where no field starts.")]
        string Interpreted);

    /// <summary>
    ///     One coil or discrete input of a range read.
    /// </summary>
    public readonly record struct BitRow(
        [StructField(Title = "Address", Description = "Protocol (base-0) bit address.")]
        int Address,
        [StructField(Title = "Value")] bool Value);
}