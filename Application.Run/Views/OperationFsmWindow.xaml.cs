using HRT.Bcl.StateMachine.Special;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;

namespace Application.Run.Views
{
    /// <summary>独立窗口：展示已 Forever 的 OperationFsm 主态/子态（不 new 第二台）。</summary>
    public partial class OperationFsmWindow : Window
    {       
        public OperationFsmWindow(StringSeqEventStateMachine2D operationFsm)
        {
            InitializeComponent();

            m_FsmView.StateMachine = operationFsm;
        }
    }
}
