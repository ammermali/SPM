using InteractiveItinerary.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InteractiveItinerary.Data.Configurations
{
    public class SegmentConfiguration : IEntityTypeConfiguration<Segment>
    {
        public void Configure(EntityTypeBuilder<Segment> builder)
        {
            builder.ToTable("Segments");

            builder.HasKey(s => s.Id);
            builder.Property(s => s.Id).ValueGeneratedOnAdd();

            builder.Property(s => s.SequenceIndex).IsRequired();
            builder.Property(s => s.DistanceMeters).IsRequired();
            builder.Property(s => s.DurationSeconds).IsRequired();
            builder.Property(s => s.Polyline).HasMaxLength(20000).IsRequired();
            builder.Property(s => s.IsEstimatedFallback).IsRequired();

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(s => s.FromStopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(s => s.ToStopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(s => new { s.ItineraryId, s.SequenceIndex });
        }
    }
}
