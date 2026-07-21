using Database.Base.Models;
using SQLite.CodeFirst;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Database.Sqlite
{
   public  class SqliteDbContext:DbContext
    {
        public DbSet<UserEntity> Users { get; set; }

        public SqliteDbContext():base("name=SqliteDbContext")
        {
            
        }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            var sqliteConnect = new SqliteCreateDatabaseIfNotExists<SqliteDbContext>(modelBuilder);

            System.Data.Entity.Database.SetInitializer(sqliteConnect);
           
          
        }
    }
}
