using Application.Alarm.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity;
using System.Linq;
using System.Runtime.Remoting.Contexts;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm.Data
{
    public class AlarmDbContext : DbContext
    {
        public DbSet<ActiveAlarmRecord> ActiveAlarms { get; set; }
        public DbSet<HistoryAlarmRecord> HistoryAlarms { get; set; }

        public AlarmDbContext() : base("name=AlarmDbContext")
        {
            // SQLite 使用 CreateDatabaseIfNotExists，不要使用 DropCreateDatabaseAlways
            Database.SetInitializer(new CreateDatabaseIfNotExists<AlarmDbContext>());
        }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ActiveAlarms 表配置
            modelBuilder.Entity<ActiveAlarmRecord>().ToTable("ActiveAlarms");
            modelBuilder.Entity<ActiveAlarmRecord>().HasKey(x => x.AlarmId);
            modelBuilder.Entity<ActiveAlarmRecord>().Property(x => x.Name).HasMaxLength(100).IsRequired();
            modelBuilder.Entity<ActiveAlarmRecord>().Property(x => x.Cause).HasMaxLength(500);
            modelBuilder.Entity<ActiveAlarmRecord>().Property(x => x.Solution).HasMaxLength(500);
            modelBuilder.Entity<ActiveAlarmRecord>().Property(x => x.Source).HasMaxLength(100);

            // HistoryAlarms 表配置
            modelBuilder.Entity<HistoryAlarmRecord>().ToTable("HistoryAlarms");
            modelBuilder.Entity<HistoryAlarmRecord>().HasKey(x => x.RecordId);
            modelBuilder.Entity<HistoryAlarmRecord>().Property(x => x.RecordId).HasDatabaseGeneratedOption(DatabaseGeneratedOption.Identity);
            modelBuilder.Entity<HistoryAlarmRecord>().Property(x => x.Name).HasMaxLength(100).IsRequired();
            modelBuilder.Entity<HistoryAlarmRecord>().Property(x => x.Cause).HasMaxLength(500);
            modelBuilder.Entity<HistoryAlarmRecord>().Property(x => x.Solution).HasMaxLength(500);
            modelBuilder.Entity<HistoryAlarmRecord>().Property(x => x.Source).HasMaxLength(100);
        }
    }
}
