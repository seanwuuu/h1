using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Services
{
    public interface ICylinderService : IDisposable
    {
        CylinderType CylinderType { get; }
        string CylinderId { get; }
        SensorType SensorType { get; }

        CylinderStatus Status { get; }

        Task<bool> ExtendAsync(CancellationToken ct = default);
        Task<bool> RetractAsync(CancellationToken ct = default);
        Task<bool> ResetAsync(CancellationToken ct = default);

        void SetDebugNoSensor(bool enabled);
    }
}
