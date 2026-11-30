// Defines the EF Core model used to persist generated image and audio metadata.
using Giraf_AI.Models;
using Microsoft.EntityFrameworkCore;

namespace Giraf_AI.Data;

/// <summary>
/// Provides the EF Core database context for generated media metadata.
/// </summary>

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<ImgQueue> ImgGenQueues { get; set; } = null!;
    public DbSet<TtsQueue> TtsQueues { get; set; } = null!;

    // <summary>
    // Configures the EF Core model for the database context.
    // </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Register enum types in the correct place in the database schema 
        modelBuilder.HasPostgresEnum<IdType>("public", "id_type");
        modelBuilder.HasPostgresEnum<LangType>("public", "language");
        modelBuilder.HasPostgresEnum<OriginApp>("public", "origin_app");

        // Configure the ImgQueue entity
        modelBuilder.Entity<ImgQueue>(entity =>
        {
            // Map the ImgQueue entity to the "imggen_queue" table
            entity.ToTable("imggen_queue");
            entity.HasKey(e => e.ImageId);
            entity.Property(e => e.Prompt).HasColumnName("prompt").HasMaxLength(500).IsRequired();
            entity.Property(e => e.ImageId).HasColumnName("image_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.MapId).HasColumnName("map_id").IsRequired();
            entity.Property(e => e.IdType).HasColumnName("id_type").HasColumnType("id_type").IsRequired();
            entity.Property(e => e.OriginApp)
                .HasColumnName("origin_app")
                .HasColumnType("origin_app")
                .IsRequired();
            entity.Property(e => e.Received).HasColumnName("received").IsRequired();
        });

        // Configure the TtsQueue entity
        modelBuilder.Entity<TtsQueue>(entity =>
        {
            // Map the TtsQueue entity to the "tts_queue" table
            entity.ToTable("tts_queue");
            entity.HasKey(e => e.TtsId);
            entity.Property(e => e.Prompt).HasColumnName("prompt").HasMaxLength(500).IsRequired();
            entity.Property(e => e.TtsId).HasColumnName("tts_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Lang).HasColumnName("language").HasColumnType("language").IsRequired();
            entity.Property(e => e.OriginApp)
                .HasColumnName("origin_app")
                .HasColumnType("origin_app")
                .IsRequired();
            entity.Property(e => e.Received).HasColumnName("received").IsRequired();
        });
    }
}
