using Application.Share.Run.StepAbstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public sealed class DelegateStep : StepBase
    {
        private readonly Func<CancellationToken, Task<StepResult>> _action;

        public DelegateStep(string name, Func<CancellationToken, Task<StepResult>> action) : base(name)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));
        }

        protected override Task<StepResult> ExecuteCoreAsync(CancellationToken ct) => _action(ct);
    }
}
