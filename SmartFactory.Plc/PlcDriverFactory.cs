using SmartFactory.Plc.Drivers;
using System;
using System.IO.Ports;

namespace SmartFactory.Plc
{
    /// <summary>
    /// Factory khởi tạo đúng Driver PLC theo ConnectionType và các tham số chuyên biệt của từng giao thức.
    /// Hỗ trợ 7 giao thức: MC_Protocol (TCP), MC_Protocol_UDP (UDP), Mitsubishi_1E, Modbus_TCP, FX_Serial, Omron_FINS, MX_Component.
    /// </summary>
    public static class PlcDriverFactory
    {
        public static IPlcDriver Create(PlcConnectionConfig config, Action<string> onLog = null)
        {
            if (config == null)
            {
                return new McProtocolDriver("127.0.0.1", 5000);
            }

            string normalizedType = "MC_PROTOCOL";
            if (!string.IsNullOrWhiteSpace(config.ConnectionType))
            {
                normalizedType = config.ConnectionType.Trim().ToUpperInvariant();
            }

            string ip = string.IsNullOrWhiteSpace(config.IP_PLC) ? "127.0.0.1" : config.IP_PLC.Trim();
            int timeoutMs = config.TimeoutMs >= 300 ? config.TimeoutMs : 2000;

            switch (normalizedType)
            {
                case "MITSUBISHI_1E":
                case "MC_1E":
                    int port1E = config.Port_PLC > 0 ? config.Port_PLC : 5000;
                    Mitsubishi1EDriver drv1E = new Mitsubishi1EDriver(ip, port1E);
                    drv1E.TimeoutMs = timeoutMs;
                    return drv1E;

                case "MODBUS_TCP":
                case "MODBUS":
                    int portModbus = config.Port_PLC > 0 ? config.Port_PLC : 502;
                    ModbusTcpDriver drvModbus = new ModbusTcpDriver(ip, portModbus);
                    drvModbus.TimeoutMs = timeoutMs;
                    if (config.StationNo >= 0 && config.StationNo <= 255)
                    {
                        drvModbus.UnitId = (byte)config.StationNo;
                    }
                    return drvModbus;

                case "FX_SERIAL":
                case "SERIAL":
                    string comPort = !string.IsNullOrWhiteSpace(config.ComPort) ? config.ComPort.Trim() : ip;
                    int baudRate = config.BaudRate > 0 ? config.BaudRate : (config.Port_PLC > 0 ? config.Port_PLC : 9600);
                    int dataBits = (config.DataBits == 7 || config.DataBits == 8) ? config.DataBits : 7;
                    Parity parity = ParseParity(config.Parity);
                    StopBits stopBits = ParseStopBits(config.StopBits);
                    return new FxSerialDriver(comPort, baudRate, dataBits, parity, stopBits, timeoutMs);

                case "OMRON_FINS":
                case "FINS_TCP":
                    int portFins = config.Port_PLC > 0 ? config.Port_PLC : 9600;
                    OmronFinsDriver drvFins = new OmronFinsDriver(ip, portFins);
                    drvFins.TimeoutMs = timeoutMs;
                    return drvFins;

                case "MX_COMPONENT":
                case "MX":
                    int stationNo = config.StationNo > 0 ? config.StationNo : config.Port_PLC;
                    string password = config.ExtraParam ?? "";
                    return new MxComponentDriver(stationNo, password, onLog);

                case "MC_PROTOCOL_UDP":
                case "MC_UDP":
                    int portMcUdp = config.Port_PLC > 0 ? config.Port_PLC : 5000;
                    string udpFrame = string.IsNullOrWhiteSpace(config.ExtraParam) ? "MC3E" : config.ExtraParam.Trim();
                    return new McProtocolUdpDriver(ip, portMcUdp, udpFrame, timeoutMs, onLog);

                case "MC_PROTOCOL":
                default:
                    int portMc = config.Port_PLC > 0 ? config.Port_PLC : 5000;
                    string tcpFrame = string.IsNullOrWhiteSpace(config.ExtraParam) ? "MC3E" : config.ExtraParam.Trim();
                    return new McProtocolDriver(ip, portMc, tcpFrame, timeoutMs, onLog);
            }
        }

        public static IPlcDriver Create(string connectionType, string ipOrCom, int portOrBaudOrStation, Action<string> onLog = null)
        {
            PlcConnectionConfig cfg = new PlcConnectionConfig();
            cfg.ConnectionType = connectionType;
            cfg.IP_PLC = ipOrCom;
            cfg.ComPort = ipOrCom;
            cfg.Port_PLC = portOrBaudOrStation;
            cfg.StationNo = portOrBaudOrStation;
            cfg.BaudRate = portOrBaudOrStation;
            return Create(cfg, onLog);
        }

        private static Parity ParseParity(string parityText)
        {
            if (string.IsNullOrWhiteSpace(parityText))
            {
                return Parity.Even;
            }

            Parity parsed;
            if (Enum.TryParse(parityText.Trim(), true, out parsed))
            {
                return parsed;
            }
            return Parity.Even;
        }

        private static StopBits ParseStopBits(string stopBitsText)
        {
            if (string.IsNullOrWhiteSpace(stopBitsText))
            {
                return StopBits.One;
            }

            string clean = stopBitsText.Trim();
            if (clean == "1")
            {
                return StopBits.One;
            }
            if (clean == "2")
            {
                return StopBits.Two;
            }

            StopBits parsed;
            if (Enum.TryParse(clean, true, out parsed))
            {
                return parsed;
            }
            return StopBits.One;
        }
    }
}
