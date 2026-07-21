using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Services
{
    public interface ICylinderManager
    {
        ReadOnlyObservableCollection<ICylinderService> Cylinders { get; }
        ObservableCollection<CylinderItem> CylinderItems { get; }

        ICylinderService GetCylinder(CylinderType cylinderType);

        CylinderItem GetCylinderItem(CylinderType cylinderType);

        void AddCylinder(CylinderConfig config);

        void RemoveCylinder(CylinderType cylinderType);

        void SetAllDualSensorCylindersDebugMode(bool enabled);

        void SetCylinderDebugMode(CylinderType cylinderType, bool enabled);
    }
}
