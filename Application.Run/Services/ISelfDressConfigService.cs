using Application.Share.Params;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.Services
{
    public interface ISelfDressConfigService
    {
        Task<DressCompositeStepParameters> LoadAsync();

        Task SaveAsync(DressCompositeStepParameters config);
    }
}
