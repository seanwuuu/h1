using Application.Run.SelfGrind.Models;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Services
{
    public interface ITableRepairWorkflowProgress
    {
        void ReportPhase(string phase);

        void ReportTelemetry(
            double wheelPositionUm,
            double wheelRpm,
            double tableRpm,
            double wheelOverloadPercent,
            double tableOverloadPercent);

        void ReportProgress(double timeProgress, double processProgress);

        void ReportStartPosition(double startPositionUm);

        void ReportEndPosition(double endPositionUm);

        void ReportWorkflowError(string message);

        void ReportOverloadAlert(bool wheelExceeded, bool tableExceeded);

        void ClearOverloadAlert();
    }

    public interface IDebugTableRepairWorkflowProgress : ITableRepairWorkflowProgress
    {
        void ReportDebugPhaseProgress(
            TableRepairWorkflowStep step,
            double phaseProgressPercent,
            double targetUm,
            double segmentStartUm);

        void ReportPhaseCompleted(TableRepairWorkflowStep completedStep);
    }

    public interface ITableRepairWorkflow
    {
        bool IsPaused { get; }

        bool IsActive { get; }

        Task<TableRepairOutcome> RunAsync(
            TableRepairRequest request,
            ITableRepairWorkflowProgress progress,
            CancellationToken cancellationToken);

        Task RequestPauseAsync();

        Task RequestStopAsync();

        Task RequestDebugStopAsync();

        Task RequestFastForwardAsync();

        void SetDebugPhaseOverrides(
            double targetUm,
            double speedUmS,
            double sparkOutSecondsOverride,
            bool active);

        void ResumeWithConfig(SelfGrindConfig config);
    }
}