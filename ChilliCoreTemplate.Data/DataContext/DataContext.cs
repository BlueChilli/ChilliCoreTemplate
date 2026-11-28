using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models.Api;
using ChilliSource.Cloud.Core.Distributed;
using ChilliSource.Cloud.Core.EntityFramework;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;
using System.Linq;
using System.Reflection;

namespace ChilliCoreTemplate.Data
{
    public partial class DataContext : DbContext, ITaskRepository, IDataProtectionKeyContext
    {
        public DbSet<DistributedLock> DistributedLocks { get; set; }
        public DbSet<SingleTaskDefinition> SingleTasks { get; set; }
        public DbSet<RecurrentTaskDefinition> RecurrentTasks { get; set; }

        public DbContext DbContext => this;

        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

        public DataContext() : base()
        {

        }

        public DataContext(DbContextOptions<DataContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            DistributedLockSetup.OnModelCreating(modelBuilder);
            TaskDefinitionSetup.OnModelCreating(modelBuilder);
            DateTimeKindAttribute.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

            modelBuilder.Entity<ApiLogEntry>().HasIndex(e => e.RequestTimestamp);
            modelBuilder.Entity<ApiLogEntry>().HasIndex(e => e.ResponseStatusCode);

            modelBuilder.Entity<ErrorLog>().HasIndex(c => c.TimeStamp);

            modelBuilder.Entity<Email>().HasIndex(c => c.TrackingId);
            modelBuilder.Entity<Email>().HasIndex(c => c.TemplateIdHash);
            modelBuilder.Entity<Email>().HasIndex(c => c.MessageIdHash);
            modelBuilder.Entity<Email>().HasIndex(c => c.DateQueued);

            modelBuilder.Entity<SmsQueueItem>().HasIndex(c => c.TemplateIdHash);
            modelBuilder.Entity<SmsQueueItem>().HasIndex(c => c.MessageIdHash);
            modelBuilder.Entity<SmsQueueItem>().HasIndex(c => c.QueuedOn);

            modelBuilder.Entity<PushNotification>().HasIndex(c => c.CreatedOn);

            modelBuilder.Entity<UserDevice>().HasIndex(c => c.PinToken);

            modelBuilder.Entity<UserSession>().HasIndex(c => c.SessionId);
            modelBuilder.Entity<UserSession>().HasIndex(c => c.SessionExpiryOn);

            modelBuilder.Entity<UserToken>().HasIndex(c => c.Token);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                //Don't cascade during delete
                foreach (var fk in entityType.GetForeignKeys().Where(fk => !fk.IsOwnership && fk.DeleteBehavior == DeleteBehavior.Cascade))
                {
                    fk.DeleteBehavior = DeleteBehavior.Restrict;
                }
            }

            //SQLite (tests only) has no native DateTimeOffset storage - the default TEXT mapping breaks
            //ordering and comparison. Store as binary instead. Never applied to SQL Server.
            //EF's DateTimeOffsetToBinaryConverter packs local ticks, so it orders by wall-clock time and hides
            //offset bugs. SQL Server's datetimeoffset compares instants, so pack UTC ticks to match it.
            if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                var offsetConverter = new ValueConverter<DateTimeOffset, long>(v => ToUtcBinary(v), v => FromUtcBinary(v));
                foreach (var property in modelBuilder.Model.GetEntityTypes()
                    .SelectMany(x => x.GetProperties())
                    .Where(x => x.ClrType == typeof(DateTimeOffset) || x.ClrType == typeof(DateTimeOffset?)))
                {
                    property.SetValueConverter(offsetConverter);
                }

                //ToJson() owned types declare a SQL Server container column type (nvarchar(max)) that SQLite
                //cannot parse, so EnsureCreated fails. Drop it and let SQLite pick its own.
                foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(x => x.IsOwned()))
                {
                    entityType.SetContainerColumnType(null);
                }
            }

            Project_OnModelCreating(modelBuilder);
        }

        //Same layout as DateTimeOffsetToBinaryConverter (offset minutes in the low 11 bits), but UTC ticks above them
        private static long ToUtcBinary(DateTimeOffset v) => ((v.UtcTicks / 1000) << 11) | ((long)v.Offset.TotalMinutes & 0x07FF);

        private static DateTimeOffset FromUtcBinary(long v)
        {
            var offsetMinutes = (int)(v & 0x07FF);
            if (offsetMinutes >= 0x0400) offsetMinutes -= 0x0800;
            return new DateTimeOffset((v >> 11) * 1000, TimeSpan.Zero).ToOffset(TimeSpan.FromMinutes(offsetMinutes));
        }

    }
}
