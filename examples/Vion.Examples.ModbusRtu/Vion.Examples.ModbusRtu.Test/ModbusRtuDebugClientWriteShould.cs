using System;
using System.Linq;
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
    ///     The write pane: each function code goes out as asked, a value that does not parse never leaves the
    ///     block, and what the device answered is on the block with its outcome.
    /// </summary>
    public class ModbusRtuDebugClientWriteShould : IDisposable
    {
        public void Dispose()
        {
            _fixture.Dispose();
        }

        private readonly DebugClientFixture _fixture = new();

        private ModbusRtuDebugClient Sut
        {
            get => _fixture.Sut;
        }

        private LogicBlockTestContext<ModbusRtuDebugClient> ArrangeWrite(WriteFunction function, int address, string value)
        {
            Sut.WriteFunction = function;
            Sut.WriteAddress = address;
            Sut.WriteValue = value;

            return Sut.CreateTestContext().Build();
        }

        [Theory]
        [InlineData("0x00FF")]
        [InlineData("-5")]
        [InlineData("65535")]
        public void AcceptHexSignedAndUnsignedSingleRegisterValues(string value)
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 3, value);

            // Act — flushed, because a refusal by the client arrives through the dispatcher, not inline
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 3);
            Assert.Empty(Sut.LastWriteError);
        }

        [Theory]
        [InlineData(WriteFunction.SingleRegister, "not a number", RegisterFieldType.None)]
        [InlineData(WriteFunction.SingleRegister, "70000", RegisterFieldType.None)]
        [InlineData(WriteFunction.SingleRegister, "0x12345", RegisterFieldType.None)]
        [InlineData(WriteFunction.SingleRegister, "0x80000000", RegisterFieldType.None)]
        [InlineData(WriteFunction.SingleRegister, "99999999999", RegisterFieldType.None)]
        [InlineData(WriteFunction.SingleCoil, "maybe", RegisterFieldType.None)]
        [InlineData(WriteFunction.MultipleCoils, "true, 2", RegisterFieldType.None)]
        [InlineData(WriteFunction.MultipleCoils, " , ", RegisterFieldType.None)]
        [InlineData(WriteFunction.MultipleRegisters, "1, x", RegisterFieldType.UInt16)]
        [InlineData(WriteFunction.MultipleRegisters, "70000", RegisterFieldType.UInt16)]
        [InlineData(WriteFunction.MultipleRegisters, "-1", RegisterFieldType.UInt32)]
        [InlineData(WriteFunction.MultipleRegisters, "1", RegisterFieldType.None)]
        public void RefuseAValueThatDoesNotParseWithoutSendingIt(WriteFunction function, string value, RegisterFieldType fieldType)
        {
            // Arrange
            Sut.WriteFieldType = fieldType;
            var ctx = ArrangeWrite(function, 0, value);

            // Act
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();

            // Assert
            Assert.NotEmpty(Sut.LastWriteError);
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Never());
        }

        [Theory]
        [InlineData(WriteFunction.MultipleRegisters, 65535, "1", RegisterFieldType.UInt32)]
        [InlineData(WriteFunction.MultipleRegisters, 65534, "1, 2, 3", RegisterFieldType.UInt16)]
        [InlineData(WriteFunction.MultipleRegisters, 65534, "ABCDE", RegisterFieldType.String)]
        [InlineData(WriteFunction.MultipleCoils, 65535, "true, false", RegisterFieldType.None)]
        public void RefuseAWritePastTheLastAddressWithoutSendingIt(WriteFunction function, int address, string value, RegisterFieldType fieldType)
        {
            // Arrange
            Sut.WriteFieldType = fieldType;
            var ctx = ArrangeWrite(function, address, value);

            // Act
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();

            // Assert
            Assert.Equal("Write address plus the number of registers or coils written exceeds the Modbus address space.", Sut.LastWriteError);
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Never());
        }

        [Theory]
        [InlineData(WriteFunction.MultipleRegisters, 65535, "1", RegisterFieldType.UInt16)]
        [InlineData(WriteFunction.MultipleRegisters, 65534, "1", RegisterFieldType.UInt32)]
        [InlineData(WriteFunction.MultipleRegisters, 65534, "ABCD", RegisterFieldType.String)]
        [InlineData(WriteFunction.MultipleCoils, 65534, "true, false", RegisterFieldType.None)]
        public void SendAWriteThatEndsOnTheLastAddress(WriteFunction function, int address, string value, RegisterFieldType fieldType)
        {
            // Arrange
            Sut.WriteFieldType = fieldType;
            var ctx = ArrangeWrite(function, address, value);

            // Act
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, (ushort)address);
            Assert.Empty(Sut.LastWriteError);
        }

        [Fact]
        public void ClearTheErrorOnceAWriteSucceeds()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 60, "1");
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteError(ctx, new OperationTimeoutException(), 60);
            ctx.FlushPendingActions();

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 60);
            ctx.FlushPendingActions();

            // Assert
            Assert.Empty(Sut.LastWriteError);
            Assert.StartsWith("FC6 @ 60 — Success,", Sut.LastWriteInfo);
        }

        [Fact]
        public void KeepTheWriteOutcomeApartFromTheReadOutcome()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 70, "1");
            Sut.WriteOnce = true;

            // Act
            Sut.Modbus.SimulateWriteError(ctx, new OperationTimeoutException(), 70);
            ctx.FlushPendingActions();

            // Assert
            Assert.Empty(Sut.LastReadError);
            Assert.Empty(Sut.LastReadInfo);
        }

        [Fact]
        public void LabelTheWriteWithTheFunctionItWasSentWith()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 80, "1");
            Sut.WriteOnce = true;

            // Act
            Sut.WriteFunction = WriteFunction.MultipleRegisters;
            Sut.Modbus.SimulateWriteResponse(ctx, 80);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("FC6 @ 80 — Success,", Sut.LastWriteInfo);
        }

        [Fact]
        public void NameTheDeviceErrorAndItsExceptionCode()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 50, "1");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteError(ctx, new ModbusException(ModbusExceptionCode.IllegalDataValue, "The value is not allowed."), 50);
            ctx.FlushPendingActions();

            // Assert — the code is on the exception, not in its message, so a message-only rendering fails here
            Assert.StartsWith("DeviceError:", Sut.LastWriteError);
            Assert.Contains("IllegalDataValue", Sut.LastWriteError);
            Assert.Contains("0x03", Sut.LastWriteError);
            Assert.Empty(Sut.LastWriteInfo);
        }

        [Fact]
        public void RefuseASecondWriteWhileOneIsPending()
        {
            // Arrange — both presses come before any answer: a simulated response answers the latest request
            // without consuming it, so press–answer–press would pass without a guard
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "1");
            Sut.WriteOnce = true;

            // Act
            Sut.WriteOnce = true;

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Once());
            Assert.Equal("A write is already pending; press again once its outcome is shown.", Sut.LastWriteError);
        }

        [Fact]
        public void RefuseAWriteWhileTheBindingIsDisabledWithoutGettingStuck()
        {
            // Arrange — a disabled binding drops a request without calling either callback
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "1");
            ctx.FlushPendingActions();
            Sut.Modbus.IsEnabled = false;
            Sut.WriteOnce = true;
            var whileDisabled = Sut.LastWriteError;
            Sut.Modbus.IsEnabled = true;

            // Act
            Sut.WriteOnce = true;

            // Assert
            Assert.Equal("The Modbus binding is disabled, so nothing was sent.", whileDisabled);
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void RefuseMoreRegistersThanOneRequestCarries()
        {
            // Arrange — 62 Float32 values are 124 registers, one over what FC16 carries
            Sut.WriteFieldType = RegisterFieldType.Float32;
            var ctx = ArrangeWrite(WriteFunction.MultipleRegisters, 0, string.Join(",", new string[62].Select(_ => "1")));

            // Act
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();

            // Assert
            // The client refuses such a write too, but with its own wording and an outcome prefix; this is the
            // block's own guard speaking.
            Assert.Equal("A single FC16 request carries at most 123 registers.", Sut.LastWriteError);
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Never());
        }

        [Fact]
        public void ReportADroppedRequestAsSuch()
        {
            // Arrange — the shared RTU handler's pending-request limit, possibly reached by another block
            var ctx = ArrangeWrite(WriteFunction.SingleCoil, 50, "true");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteError(ctx, new PendingRequestsLimitReachedException(100), 50);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("Dropped:", Sut.LastWriteError);
        }

        [Fact]
        public void ReportATimeoutAsSuch()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleCoil, 50, "true");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteError(ctx, new OperationTimeoutException(), 50);
            ctx.FlushPendingActions();

            // Assert
            Assert.StartsWith("Timeout:", Sut.LastWriteError);
        }

        [Fact]
        public void WriteASingleCoil()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleCoil, 4, "on");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 4);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 4);
            Assert.StartsWith("FC5 @ 4 — Success,", Sut.LastWriteInfo);
        }

        [Fact]
        public void WriteASingleRegisterAndShowItsOutcome()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 10, "1234");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 10);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 10);
            Assert.StartsWith("FC6 @ 10 — Success,", Sut.LastWriteInfo);
            Assert.Empty(Sut.LastWriteError);
        }

        [Fact]
        public void WriteAgainOnceAValueWasRefused()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "not a number");
            Sut.WriteOnce = true;
            Sut.WriteValue = "1";

            // Act
            Sut.WriteOnce = true;

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void WriteAgainOnceTheClientRefusedTheRequest()
        {
            // Arrange — the client refuses a unit id above 255 and answers through the dispatcher
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "1");
            Sut.UnitId = 300;
            Sut.WriteOnce = true;
            ctx.FlushPendingActions();
            Sut.UnitId = 1;

            // Act
            Sut.WriteOnce = true;

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void WriteAgainOnceTheOutcomeArrived()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "1");
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 5);
            ctx.FlushPendingActions();

            // Act
            Sut.WriteOnce = true;

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Exactly(2));
        }

        [Fact]
        public void WriteAgainOnceTheTextCouldNotBeEncoded()
        {
            // Arrange — an encoding outside the enum is refused by the converter the block calls itself, not by
            // the client, so no callback follows it
            Sut.WriteFieldType = RegisterFieldType.String;
            Sut.WriteTextEncoding = (TextEncoding)99;
            var ctx = ArrangeWrite(WriteFunction.MultipleRegisters, 5, "AB");
            Sut.WriteOnce = true;
            var refusal = Sut.LastWriteError;
            Sut.WriteTextEncoding = TextEncoding.Ascii;

            // Act
            Sut.WriteOnce = true;

            // Assert
            Assert.NotEmpty(refusal);
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Once());
        }

        [Fact]
        public void WriteAgainOnceTheWriteFailed()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.SingleRegister, 5, "1");
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteError(ctx, new OperationTimeoutException(), 5);
            ctx.FlushPendingActions();

            // Act
            Sut.WriteOnce = true;

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, times: Times.Exactly(2));
        }

        [Fact]
        public void WriteMultipleCoils()
        {
            // Arrange
            var ctx = ArrangeWrite(WriteFunction.MultipleCoils, 20, "true, false, 1");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 20);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 20);
            Assert.StartsWith("FC15 @ 20 — Success,", Sut.LastWriteInfo);
        }

        [Fact]
        public void WriteMultipleRegistersAsText()
        {
            // Arrange
            Sut.WriteFieldType = RegisterFieldType.String;
            var ctx = ArrangeWrite(WriteFunction.MultipleRegisters, 40, "DALE");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 40);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 40);
            Assert.StartsWith("FC16 @ 40 — Success,", Sut.LastWriteInfo);
        }

        [Fact]
        public void WriteMultipleRegistersUnderTheChosenFieldType()
        {
            // Arrange
            Sut.WriteFieldType = RegisterFieldType.Float32;
            var ctx = ArrangeWrite(WriteFunction.MultipleRegisters, 30, "1.5, 2.5");

            // Act
            Sut.WriteOnce = true;
            Sut.Modbus.SimulateWriteResponse(ctx, 30);
            ctx.FlushPendingActions();

            // Assert
            ctx.VerifyModbusWriteSent(Sut.Modbus, 30);
            Assert.StartsWith("FC16 @ 30 — Success,", Sut.LastWriteInfo);
        }
    }
}