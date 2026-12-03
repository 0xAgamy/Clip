using System;
using Clips.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clips.Infrastructure.Persistence.EntityMapping;

public class PlaylistItemMapping : IEntityTypeConfiguration<PlaylistItem>
{
    public void Configure(EntityTypeBuilder<PlaylistItem> builder)
    {
        builder.ToTable("PlaylistItems");

        builder.HasKey(pi => new { pi.PlaylistId, pi.VideoId });

        builder.HasOne(pi => pi.Playlist)
            .WithMany(p => p.Items)
            .HasForeignKey(pi => pi.PlaylistId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(pi => pi.Video)
            .WithMany(v => v.PlaylistItems)
            .HasForeignKey(pi => pi.VideoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
