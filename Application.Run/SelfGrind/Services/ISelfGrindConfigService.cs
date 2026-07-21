using Application.Run.SelfGrind.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Services
{
    public interface ISelfGrindConfigService
    {
        Task<SelfGrindConfig> LoadAsync();

        Task SaveAsync(SelfGrindConfig config);
    }
}
