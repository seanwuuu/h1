using Application.Share.Run.StepAbstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public class CompositeStep : StepBase
    {
        private readonly List<StepBase> _subSteps;
        private int _currentSubIndex;
        private readonly Dictionary<string, StepBase> _faultHandlers = new Dictionary<string, StepBase>();

        /// <summary>
        /// 在开始执行子步骤时触发，参数为子步骤实例。
        /// </summary>
        public event Action<StepBase> SubStepStarted;

        public CompositeStep(string name, IEnumerable<StepBase> subSteps) : base(name)
        {
            _subSteps = subSteps.ToList();
            _currentSubIndex = 0;
        }

        /// <summary>
        /// 注册一个故障处理步（正常情况下不会执行，仅在子步骤失败并跳转时运行）
        /// </summary>
        /// <param name="name">故障步的名称（与 FailureJumpToStepName 匹配）</param>
        /// <param name="faultStep">故障步骤实例</param>
        public void RegisterFaultHandler(string name, StepBase faultStep)
        {
            _faultHandlers[name] = faultStep;
        }

        protected override async Task<StepResult> ExecuteCoreAsync(CancellationToken ct)
        {
            _currentSubIndex = 0;
            while (_currentSubIndex < _subSteps.Count)
            {
                var subStep = _subSteps[_currentSubIndex];
                // 触发子步骤开始事件（用于更新 UI 显示）
                SubStepStarted?.Invoke(subStep);

                var result = await subStep.RunAsync(ct);

                if (result == StepResult.Success)
                {
                    _currentSubIndex++;
                }
                else if (result == StepResult.Failure)
                {
                    string jumpTarget = subStep.FailureJumpToStepName;
                    if (!string.IsNullOrEmpty(jumpTarget))
                    {
                        // 优先检查动态注册的故障处理步
                        if (_faultHandlers.TryGetValue(jumpTarget, out var faultStep))
                        {
                            // 执行故障处理步
                            var faultResult = await faultStep.RunAsync(ct);
                            // 故障处理完成后，复合步骤结束（不再继续执行后续子步骤）
                            // 可根据故障处理的结果决定返回 Success 还是 Failure
                            return faultResult == StepResult.Success ? StepResult.Success : StepResult.Failure;
                        }
                        else
                        {
                            // 尝试在子步骤列表中查找跳转目标（原有逻辑）
                            int targetIndex = _subSteps.FindIndex(s => s.Name == jumpTarget);
                            if (targetIndex >= 0 && targetIndex != _currentSubIndex)
                            {
                                _currentSubIndex = targetIndex;
                                continue;
                            }
                        }
                    }
                    // 无法跳转，复合步骤失败
                    return StepResult.Failure;
                }
                else if (result == StepResult.CriticalError)
                {
                    return StepResult.CriticalError;
                }
            }
            return StepResult.Success;
        }

        public override void Reset()
        {
            base.Reset();
            _currentSubIndex = 0;
            foreach (var step in _subSteps)
                step.Reset();
            // 同时重置所有注册的故障步（可选）
            foreach (var faultStep in _faultHandlers.Values)
                faultStep.Reset();
        }
    }
}