using Application.Share.Run.StepAbstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public class FuncStep : StepBase
    {
        private readonly Func<CancellationToken, Task<StepResult>> _executeFunc;

        public FuncStep(string name, Func<CancellationToken, Task<StepResult>> executeFunc) : base(name)
        {
            _executeFunc = executeFunc ?? throw new ArgumentNullException(nameof(executeFunc));
        }

        protected override async Task<StepResult> ExecuteCoreAsync(CancellationToken ct)
        {
            return await _executeFunc(ct);
        }
    }
}
