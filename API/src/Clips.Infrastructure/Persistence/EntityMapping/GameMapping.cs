using Clips.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clips.Infrastructure.Persistence.EntityMapping;

public class GameMapping : IEntityTypeConfiguration<Game>
{
    public void Configure(EntityTypeBuilder<Game> builder)
    {
        builder.HasKey(game => game.Id);

        builder.Property(game => game.Name)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(game => game.NormalizedName)
            .HasMaxLength(150)
            .IsRequired();

        builder.HasIndex(game => game.NormalizedName)
            .IsUnique();

        builder.Property(game => game.CoverKey)
            .HasMaxLength(512);
    }
}
