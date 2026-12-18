using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Moq;
using Vion.Dale.Sdk.Modbus.Core.Conversion;
using Vion.Dale.Sdk.Modbus.Core.Exceptions;
using Vion.Dale.Sdk.Modbus.Rtu;
using Vion.Dale.Sdk.Modbus.Rtu.TestKit;
using Vion.Dale.Sdk.TestKit;
using Vion.Examples.ModbusRtu.LogicBlocks;
using Xunit;

namespace Vion.Examples.ModbusRtu.Test
{
    /// <summary>
    ///     The read pane, including the part that matters most on a real device: whether the bytes that came
    ///     back are being interpreted the way the device meant them.
    /// </summary>
    public class ModbusRtuDebugClientReadShould : IDisposable
    {
        public void Dispose()
        {
            _fixture.Dispose();
        }

        /// <summary>Single-precision π in Modbus wire order (big-endian bytes, most significant word first).</summary>
        private static readonly byte[] PiMswFirst = { 0x40, 0x49, 0x0F, 0xDB };

        /// <summary>The same π with its two registers exchanged — the classic word-order trap.</summary>
        private static readonly byte[] PiLswFirst = { 0x0F, 0xDB, 0x40, 0x49 };

        private readonly DebugClientFixture _fixture = new();

        private ModbusRtuDebugClient Sut
        {
            get => _fixture.Sut;
        }

        private LogicBlockTestContext<ModbusRtuDebugClient> ArrangeRead(ReadFunction function, int address, int quantity, RegisterFieldType fieldType)
        {
            Sut.ReadFunction = function;
            Sut.Address = address;
            Sut.Quantity = quantity;
            Sut.ReadFieldType = fieldType;

            return Sut.CreateTestContext().Build();
        }

        [Theory]
        [InlineData(ReadFunction.HoldingRegisters, 126, 125)]
        [InlineData(ReadFunction.InputRegisters, 200, 125)]
        [InlineData(ReadFunction.Coils, 2001, 2000)]
        [InlineData(ReadFunction.DiscreteInputs, 2500, 2000)]
        public void RejectAQuantityAboveTheModbusLimitWithoutSendingIt(ReadFunction function, int quantity, int limit)
        {
            // Arrange
            var ctx = ArrangeRead(function, 0, quantity, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            ctx.FlushPendingActions();

            // Assert
            // The client refuses such a read too, but with its own wording and an outcome prefix; this is the
            // block's own guard speaking.
            Assert.Equal($"Quantity must be between 1 and {limit} for this function.", Sut.LastReadError);
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Never());
        }

        [Fact]
        public void ClearTheErrorOnceAReadSucceeds()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new OperationTimeoutException());
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Assert
            Assert.NotEmpty(Sut.Registers);
            Assert.Empty(Sut.LastReadError);
        }

        [Fact]
        public void DecodeAsciiStringOntoTheFirstRow()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 20, 4, RegisterFieldType.String);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, Encoding.ASCII.GetBytes("DALE-RTU"));
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("DALE-RTU", Sut.Registers[0].Interpreted);
            Assert.All(Sut.Registers.Skip(1), row => Assert.Empty(row.Interpreted));
        }

        [Fact]
        public void DecodeFloat32UnderTheConfiguredWordOrder()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 6, 2, RegisterFieldType.Float32);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, PiMswFirst);
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal(3.14159274f, float.Parse(Sut.Registers[0].Interpreted, CultureInfo.InvariantCulture), 5);

            // The interpreted value belongs to the register the field starts at; the second register of the
            // pair carries no field of its own.
            Assert.Empty(Sut.Registers[1].Interpreted);
        }

        [Fact]
        public void DecodeFloat64AcrossFourRegisters()
        {
            // Arrange — Euler's number, 0x4005BF0A8B145769 in IEEE-754 double precision
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 16, 4, RegisterFieldType.Float64);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x40, 0x05, 0xBF, 0x0A, 0x8B, 0x14, 0x57, 0x69 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal(Math.E, double.Parse(Sut.Registers[0].Interpreted, CultureInfo.InvariantCulture), 12);
            Assert.All(Sut.Registers.Skip(1), row => Assert.Empty(row.Interpreted));
        }

        [Fact]
        public void DecodeNegativeInt32()
        {
            // Arrange — -123456 is 0xFFFE1DC0
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 4, 2, RegisterFieldType.Int32);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0xFF, 0xFE, 0x1D, 0xC0 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("-123456", Sut.Registers[0].Interpreted);
        }

        [Fact]
        public void DecodeTheSameBytesDifferentlyWhenTheByteOrderIsFlipped()
        {
            // Arrange — 0x1234 on the wire; asymmetric, so an unswapped read cannot pass for a swapped one
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.UInt16);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x12, 0x34 });
            ctx.FlushPendingActions();
            var withStandardOrder = Sut.Registers[0].Interpreted;

            // Act
            Sut.ReadByteOrder = ByteOrder.LsbToMsb;
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x12, 0x34 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal(0x1234.ToString(CultureInfo.InvariantCulture), withStandardOrder);
            Assert.Equal(0x3412.ToString(CultureInfo.InvariantCulture), Sut.Registers[0].Interpreted);
        }

        [Fact]
        public void DecodeTheSameBytesDifferentlyWhenTheWordOrderIsFlipped()
        {
            // Arrange — the registers are exchanged, so only the matching word order produces π
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 8, 2, RegisterFieldType.Float32);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, PiLswFirst);
            ctx.FlushPendingActions();
            var withStandardOrder = float.Parse(Sut.Registers[0].Interpreted, CultureInfo.InvariantCulture);

            // Act
            Sut.ReadWordOrder32 = WordOrder32.LswToMsw;
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, PiLswFirst);
            ctx.FlushPendingActions();

            // Assert
            Assert.NotEqual(3.14159274f, withStandardOrder, 5);
            Assert.Equal(3.14159274f, float.Parse(Sut.Registers[0].Interpreted, CultureInfo.InvariantCulture), 5);
        }

        [Fact]
        public void EnableTheBindingWhenReady()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);

            // Act
            ctx.FlushPendingActions();

            // Assert
            Assert.True(Sut.Modbus.IsEnabled);
        }

        [Fact]
        public void KeepThePreviousRowsWhenAReadFails()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x2A });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new OperationTimeoutException());
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal(42, Assert.Single(Sut.Registers).Unsigned);
            Assert.StartsWith("Timeout:", Sut.LastReadError);
        }

        [Fact]
        public void LeaveTheInterpretedColumnBlankWhereAFieldWouldNotFit()
        {
            // Arrange — three registers cannot hold two 32-bit values
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 0, 3, RegisterFieldType.Float32);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x40, 0x49, 0x0F, 0xDB, 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Assert
            Assert.NotEmpty(Sut.Registers[0].Interpreted);
            Assert.Empty(Sut.Registers[1].Interpreted);
            Assert.Empty(Sut.Registers[2].Interpreted);
        }

        [Fact]
        public void NameTheDeviceErrorAndItsExceptionCode()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 100, 2, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new ModbusException(ModbusExceptionCode.IllegalDataAddress, "The address is not valid."), 100);
            ctx.FlushPendingActions();

            // Assert — the code is on the exception, not in its message, so a message-only rendering fails here
            Assert.StartsWith("DeviceError:", Sut.LastReadError);
            Assert.Contains("IllegalDataAddress", Sut.LastReadError);
            Assert.Contains("0x02", Sut.LastReadError);
        }

        [Fact]
        public void PopulateBitsRatherThanRegistersForCoilReads()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.Coils, 8, 3, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, ModbusResponseBuilder.FromBools(true, false, true), 8);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, 8, 3);
            Assert.Equal(new[] { true, false, true }, Sut.Bits.Select(bit => bit.Value));
            Assert.Equal(new[] { 8, 9, 10 }, Sut.Bits.Select(bit => bit.Address));
            Assert.Empty(Sut.Registers);
            Assert.StartsWith("FC1 @ 8 x 3 — Success,", Sut.LastReadInfo);
        }

        [Fact]
        public void ReadAgainOnceTheAnswerArrived()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Exactly(2));
        }

        [Fact]
        public void ReadAgainOnceTheAnswerHadTheWrongLength()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 2, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Exactly(2));
        }

        [Fact]
        public void ReadAgainOnceTheClientRefusedTheRequest()
        {
            // Arrange — the client refuses a unit id above 255 and answers through the dispatcher
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.UnitId = 300;
            Sut.ReadOnce = true;
            ctx.FlushPendingActions();
            Sut.UnitId = 1;

            // Act
            Sut.ReadOnce = true;

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void ReadAgainOnceTheReadFailed()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new OperationTimeoutException());
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Exactly(2));
        }

        [Fact]
        public void ReadDiscreteInputsAsBits()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.DiscreteInputs, 5, 1, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, ModbusResponseBuilder.FromBools(true), 5);
            ctx.FlushPendingActions();

            // Assert
            Assert.True(Sut.Bits[0].Value);
            Assert.StartsWith("FC2 @ 5 x 1 — Success,", Sut.LastReadInfo);
        }

        [Fact]
        public void ReadHoldingRegistersAsRawBytesAndBothSixteenBitReadings()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 100, 2, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x12, 0x34, 0xFF, 0xFE }, 100);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, 100, 2);
            Assert.Equal(new[] { 100, 101 }, Sut.Registers.Select(row => row.Address));
            Assert.Equal(new[] { "12 34", "FF FE" }, Sut.Registers.Select(row => row.Hex));
            Assert.Equal(new[] { 0x1234, 0xFFFE }, Sut.Registers.Select(row => row.Unsigned));
            Assert.Equal(new[] { 0x1234, -2 }, Sut.Registers.Select(row => row.Signed));
            Assert.Empty(Sut.Bits);
            Assert.StartsWith("FC3 @ 100 x 2 — Success,", Sut.LastReadInfo);
        }

        [Fact]
        public void RefuseAReadWhileTheBindingIsDisabledWithoutGettingStuck()
        {
            // Arrange — a disabled binding drops a request without calling either callback
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            ctx.FlushPendingActions();
            Sut.Modbus.IsEnabled = false;
            Sut.ReadOnce = true;
            var whileDisabled = Sut.LastReadError;
            Sut.Modbus.IsEnabled = true;

            // Act
            Sut.ReadOnce = true;

            // Assert
            Assert.Equal("The Modbus binding is disabled, so nothing was sent.", whileDisabled);
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void RefuseASecondReadWhileOneIsPending()
        {
            // Arrange — both presses come before any answer: a simulated response answers the latest request
            // without consuming it, so press–answer–press would pass without a guard
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;

            // Act
            Sut.ReadOnce = true;

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Once());
            Assert.Equal("A read is already pending; its answer will replace these results.", Sut.LastReadError);
        }

        [Fact]
        public void RejectARangeBeyondTheAddressSpaceWithoutSendingIt()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 65535, 2, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("Start address plus quantity exceeds the Modbus address space.", Sut.LastReadError);
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Never());
        }

        [Fact]
        public void ReplaceBitsWithRegisterRowsWhenTheFunctionChanges()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.Coils, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, ModbusResponseBuilder.FromBools(true));
            ctx.FlushPendingActions();

            // Act
            Sut.ReadFunction = ReadFunction.HoldingRegisters;
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Empty(Sut.Bits);
            Assert.Single(Sut.Registers);
        }

        [Fact]
        public void ReplacePreviousResultsWithTheLatestRead()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.UInt16);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x02 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("2", Assert.Single(Sut.Registers).Interpreted);
        }

        [Fact]
        public void ReplaceRegisterRowsWithBitsWhenTheFunctionChanges()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadFunction = ReadFunction.Coils;
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, ModbusResponseBuilder.FromBools(true));
            ctx.FlushPendingActions();

            // Assert
            Assert.Empty(Sut.Registers);
            Assert.Single(Sut.Bits);
        }

        [Fact]
        public void ReportADroppedRequestAsSuch()
        {
            // Arrange — the shared RTU handler's pending-request limit, possibly reached by another block
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 100, 2, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new PendingRequestsLimitReachedException(100), 100);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("Dropped:", Sut.LastReadError);
        }

        [Fact]
        public void ReportAResponseLongerThanRequestedAsAReadError()
        {
            // Arrange — a good read first, so rows left untouched are told apart from rows never filled
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x2A });
            ctx.FlushPendingActions();

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01, 0x00, 0x02 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("The provider reported Success but returned 4 bytes; a quantity of 1 needs 2, so the rows were not updated.", Sut.LastReadError);
            Assert.Equal(42, Assert.Single(Sut.Registers).Unsigned);
        }

        [Fact]
        public void ReportAResponseShorterThanRequestedAsAReadError()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 3, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01, 0x00, 0x02 });
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("The provider reported Success but returned 4 bytes; a quantity of 3 needs 6, so the rows were not updated.", Sut.LastReadError);
            Assert.Empty(Sut.Registers);
        }

        [Fact]
        public void ReportATimeoutAsSuch()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 100, 2, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadError(ctx, new OperationTimeoutException(), 100);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("Timeout:", Sut.LastReadError);
        }

        [Fact]
        public void SendNothingUntilReadNowIsPressed()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.HoldingRegisters, 0, 1, RegisterFieldType.None);

            // Act
            ctx.AdvanceTime(TimeSpan.FromMinutes(10));

            // Assert
            ctx.VerifyModbusReadSent(Sut.Modbus, times: Times.Never());
        }

        [Fact]
        public void ShowTheFunctionCodeAndOutcomeOfASuccessfulRead()
        {
            // Arrange
            var ctx = ArrangeRead(ReadFunction.InputRegisters, 7, 1, RegisterFieldType.None);

            // Act
            Sut.ReadOnce = true;
            Sut.Modbus.SimulateReadResponse(ctx, new byte[] { 0x00, 0x01 }, 7);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("FC4 @ 7 x 1 — Success,", Sut.LastReadInfo);
            Assert.Empty(Sut.LastReadError);
        }
    }
}