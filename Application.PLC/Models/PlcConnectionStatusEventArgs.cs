using System;

namespace Application.PLC.Models
{
    public class PlcConnectionStatusEventArgs : EventArgs
    {
        public bool IsConnected { get; set; }
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }

        public PlcConnectionStatusEventArgs()
        {
            Timestamp = DateTime.Now;
        }

        public PlcConnectionStatusEventArgs(bool isConnected, string message)
        {
            IsConnected = isConnected;
            Message = message;
            Timestamp = DateTime.Now;
        }

        public override string ToString()
        {
            return $"[{Timestamp:HH:mm:ss}] {(IsConnected ? "已连接" : "已断开")}: {Message}";
        }
    }
}