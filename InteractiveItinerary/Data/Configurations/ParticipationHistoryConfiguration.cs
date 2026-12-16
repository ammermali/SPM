using InteractiveItinerary.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace InteractiveItinerary.Data.Configurations
{
    public class ParticipationHistoryConfiguration : IEntityTypeConfiguration<ParticipationHistory>
    {
        private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
            v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        public void Configure(EntityTypeBuilder<ParticipationHistory> builder)
        {
            builder.ToTable("ParticipationHistories", table =>
            {
                table.HasCheckConstraint("CK_ParticipationHistories_PreviousStatus", "\"PreviousStatus\" IN ('CLOSED', 'OPEN')");
                table.HasCheckConstraint("CK_ParticipationHistories_NewStatus", "\"NewStatus\" IN ('CLOSED', 'OPEN')");
            });

            builder.HasKey(h => h.Id);
            builder.Property(h => h.Id).ValueGeneratedOnAdd();

            builder.Property(h => h.ItineraryId).IsRequired();
            builder.Property(h => h.EditorId).IsRequired();

            builder.Property(h => h.PreviousStatus)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(h => h.NewStatus)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            builder.Property(h => h.ChangedAtUtc)
                .IsRequired()
                .HasConversion(UtcConverter);

            builder.HasOne<Itinerary>()
                .WithMany()
                .HasForeignKey(h => h.ItineraryId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(h => new { h.ItineraryId, h.ChangedAtUtc });
        }
    }
}
