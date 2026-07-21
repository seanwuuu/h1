using System.Collections.Generic;

namespace Application.Main.ViewModels
{
    /// <summary>Grindler OPC 握手点位目录（与机台 DI/DO 分离；Name 对齐 plc_variables.json）。</summary>
    public static class MachineIOPlcSignalCatalog
    {
        public sealed class SignalDef
        {
            public int Index { get; set; }
            public string Name { get; set; }
            public string Label { get; set; }
            public bool IsOutput { get; set; }
        }

        /// <summary>PLC→PC（上位机只读显示）。</summary>
        public static IReadOnlyList<SignalDef> Inputs { get; } = new[]
        {
            In(0, "PlcIn_RequestVacuum1On", "Request Vacuum1 ON"),
            In(1, "PlcIn_RequestVacuum2On", "Request Vacuum2 ON"),
            In(2, "PlcIn_RequestVacuum3On", "Request Vacuum3 ON"),
            In(3, "PlcIn_RequestVacuum1Off", "Request Vacuum1 OFF"),
            In(4, "PlcIn_RequestVacuum2Off", "Request Vacuum2 OFF"),
            In(5, "PlcIn_RequestVacuum3Off", "Request Vacuum3 OFF"),
            In(6, "PlcIn_LoadingComplete", "Loading Complete"),
            In(7, "PlcIn_UnloadingComplete", "UnLoading Complete"),
            In(8, "PlcIn_Safety", "Safety"),
            In(9, "PlcIn_Error", "Error"),
            In(10, "PlcIn_EmgStop", "EMG Stop"),
            In(11, "PlcIn_ErrorCancel", "Error Cancel"),
            In(12, "PlcIn_Workpiece1", "Work piece1"),
            In(13, "PlcIn_Workpiece2", "Work piece2"),
            In(14, "PlcIn_Workpiece3", "Work piece3"),
            In(15, "PlcIn_LotEnd", "Lot end"),
            In(16, "PlcIn_LoadingReady", "Loading Ready"),
            In(17, "PlcIn_UnloadingReady", "UnLoading Ready"),
            In(18, "PlcIn_SpinTableRequest", "Spin Table"),
            In(19, "PlcIn_RequestBottomAir", "Request Bottom Air"),
        };

        /// <summary>PC→PLC（上位机可写）。</summary>
        public static IReadOnlyList<SignalDef> Outputs { get; } = new[]
        {
            Out(0, "PlcOut_Vacuum1OnFinished", "Vacuum1 ON Finished"),
            Out(1, "PlcOut_Vacuum2OnFinished", "Vacuum2 ON Finished"),
            Out(2, "PlcOut_Vacuum3OnFinished", "Vacuum3 ON Finished"),
            Out(3, "PlcOut_Vacuum1OffFinished", "Vacuum1 OFF Finished"),
            Out(4, "PlcOut_Vacuum2OffFinished", "Vacuum2 OFF Finished"),
            Out(5, "PlcOut_Vacuum3OffFinished", "Vacuum3 OFF Finished"),
            Out(6, "PlcOut_LoadingRequest", "Loading Request"),
            Out(7, "PlcOut_UnloadingRequest", "UnLoading Request"),
            Out(8, "PlcOut_InnerDoorOpen", "Inner Door Open"),
            Out(9, "PlcOut_Error", "Error"),
            Out(10, "PlcOut_EmgStop", "EMG Stop"),
            Out(11, "PlcOut_ErrorCancel", "Error Cancel"),
            Out(12, "PlcOut_Workpiece1", "Work piece1"),
            Out(13, "PlcOut_Workpiece2", "Work piece2"),
            Out(14, "PlcOut_Workpiece3", "Work piece3"),
            Out(15, "PlcOut_CycleStop", "Cycle Stop"),
            Out(16, "PlcOut_SpinTable", "Spin Table"),
            Out(17, "PlcOut_TableReady", "Table Ready"),
        };

        private static SignalDef In(int index, string name, string label) =>
            new SignalDef { Index = index, Name = name, Label = label, IsOutput = false };

        private static SignalDef Out(int index, string name, string label) =>
            new SignalDef { Index = index, Name = name, Label = label, IsOutput = true };
    }
}
