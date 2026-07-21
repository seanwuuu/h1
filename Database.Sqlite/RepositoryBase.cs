using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Database.Sqlite
{
   public abstract class RepositoryBase
    {
        protected static SqliteDbContext db { get; } = new Lazy<SqliteDbContext>().Value;
    }
}
