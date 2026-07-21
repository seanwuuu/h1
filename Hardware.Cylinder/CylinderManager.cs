using DynamicData;
using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Models;
using Hardware.Cylinder.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder
{
    public class CylinderManager : ICylinderManager
    {
        private readonly IControlCard ControlCard;
        private readonly SourceCache<ICylinderService, string> _cylinderCache;
        private readonly ReadOnlyObservableCollection<ICylinderService> _cylinders;
        private readonly ObservableCollection<CylinderItem> _cylinderItems;

        public ReadOnlyObservableCollection<ICylinderService> Cylinders => _cylinders;
        public ObservableCollection<CylinderItem> CylinderItems => _cylinderItems;

        public CylinderManager(IControlCard controlCard)
        {
            ControlCard = controlCard;
            _cylinderItems = new ObservableCollection<CylinderItem>();
            _cylinderCache = new SourceCache<ICylinderService, string>(s => s.CylinderId);

            _cylinderCache.Connect()
                .Bind(out _cylinders)
                .Subscribe(changeSet =>
                {
                    foreach (var change in changeSet)
                    {
                        if (change.Reason == ChangeReason.Add)
                        {
                            _cylinderItems.Add(new CylinderItem(change.Current));
                        }
                        else if (change.Reason == ChangeReason.Remove)
                        {
                            var item = _cylinderItems.FirstOrDefault(x => x.CylinderId == change.Current.CylinderId);
                            if (item != null)
                            {
                                _cylinderItems.Remove(item);
                            }
                        }
                    }
                });
        }

        public void AddCylinder(CylinderConfig config)
        {
            if (_cylinderCache.Lookup(config.CylinderId).HasValue)
                throw new InvalidOperationException($"气缸 {config.CylinderType} 已存在");

            var service = new CylinderService(ControlCard, config);
            _cylinderCache.AddOrUpdate(service);
        }

        public void RemoveCylinder(CylinderType cylinderType)
        {
            var cylinderId = cylinderType.ToString();
            var result = _cylinderCache.Lookup(cylinderId);
            if (result.HasValue)
            {
                result.Value.Dispose();
                _cylinderCache.Remove(cylinderId);
            }
        }

        public ICylinderService GetCylinder(CylinderType cylinderType)
        {
            var cylinderId = cylinderType.ToString();
            var result = _cylinderCache.Lookup(cylinderId);
            return result.HasValue ? result.Value : null;
        }

        public CylinderItem GetCylinderItem(CylinderType cylinderType)
        {
            return _cylinderItems.FirstOrDefault(x => x.CylinderType == cylinderType);
        }

        public void SetAllDualSensorCylindersDebugMode(bool enabled)
        {
            foreach (var service in _cylinderCache.Items)
            {
                if (service.SensorType == SensorType.DualSensor)
                {
                    service.SetDebugNoSensor(enabled);
                }
            }
        }

      
        public void SetCylinderDebugMode(CylinderType cylinderType, bool enabled)
        {
            var service = GetCylinder(cylinderType);
            if (service != null && service.SensorType == SensorType.DualSensor)
            {
                service.SetDebugNoSensor(enabled);
            }
        }
    }
}
