using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Reflection.Emit;
using TaskManagement.Domain.Entities;

namespace TaskManagement.Infrastructure.Data.Configurations
{
    public class TaskConfiguration: IEntityTypeConfiguration<TaskModel>
    {
        public void Configure(EntityTypeBuilder<TaskModel> builder) //EntityTypeBuilder<TaskModel> :TaskModel entity'sinin yapılandırılmasını sağlayan nesnedir.
        {
            // Table Mapping
            builder.ToTable("Tasks");

            // Primary Key
            builder.HasKey(x => x.Id); //TaskModel entity'sinin Primary Key alanı Id property'sidir.

            // Indexes
            builder.HasIndex(x => x.Title);

            builder.HasIndex(x => new // 2 alanlı index oluşturmak için HasIndex metodu kullanılır
            {
                x.UserId,
                x.IsCompleted
            });

            // SQL Server tarafından yönetilen concurrency token oluşturur.
            builder.Property(x => x.RowVersion)
                .IsRowVersion();


            /*
             şöyle yazıyorduk:
                modelBuilder.Entity<TaskModel>()
                    .Property(x => x.Title)
                    .IsRequired()
                    .HasMaxLength(200);

            Artık doğrudan:
                builder.Property(x => x.Title)
                    .IsRequired()
                    .HasMaxLength(200);

            yazabiliriz.
            Çünkü builder zaten TaskModel entity'sini temsil ediyor.
             */

            // Properties
            builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.CreatedDate).HasColumnName("CreatedAt").HasColumnType("datetime2");

            // Relationships
            builder.HasOne(x => x.User).WithMany(x => x.Tasks).HasForeignKey(x => x.UserId).IsRequired().OnDelete(DeleteBehavior.Restrict);
            builder.HasMany(x => x.Tags).WithMany(x => x.Tasks);
            /*
             HasOne: Bir TaskModel'in bir tane User'ı vardır.
            WithMany():Bir User'ın birden fazla TaskModel'i olabilir.
            HasForeignKey():
            */

            // Seed Data
            builder.HasData(new
            {
                Id = 1,
                Title = "Master EF Core",
                Description = "Learn Entity Framework Core basics",
                IsCompleted = false,
                CreatedDate = new DateTime(2026, 9, 22),
                IsDeleted = false,
                DeletedDate = (DateTime?)null,
                Priority = 1,
                UserId = 1
            },
            new
            {
                Id = 2,
                Title = "Learn Migrations",
                Description = "Practice EF Core migrations",
                IsCompleted = false,
                CreatedDate = new DateTime(2026, 9, 22),
                IsDeleted = false,
                DeletedDate = (DateTime?)null,
                Priority = 2,
                UserId = 1
            });
        }
    }
}
