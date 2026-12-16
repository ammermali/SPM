using InteractiveItinerary.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace InteractiveItinerary.Data.Configurations
{
    public class ExperienceConfiguration : IEntityTypeConfiguration<Experience>
    {
        private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
            v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        public void Configure(EntityTypeBuilder<Experience> builder)
        {
            builder.ToTable("Experiences", table =>
            {
                table.HasCheckConstraint("CK_Experiences_Status", "\"Status\" IN ('PENDING', 'APPROVED', 'REJECTED')");
                table.HasCheckConstraint("CK_Experiences_PriceIndication", "\"PriceIndication\" >= 0");
                table.HasCheckConstraint("CK_Experiences_DetourDurationSeconds", "\"DetourDurationSeconds\" >= 0");
                table.HasCheckConstraint("CK_Experiences_Latitude", "\"Latitude\" BETWEEN -90 AND 90");
                table.HasCheckConstraint("CK_Experiences_Longitude", "\"Longitude\" BETWEEN -180 AND 180");
                table.HasCheckConstraint("CK_Experiences_Title_NotEmpty", "length(trim(\"Title\")) > 0");
                table.HasCheckConstraint("CK_Experiences_Description_NotEmpty", "length(trim(\"Description\")) > 0");
                table.HasCheckConstraint("CK_Experiences_Address_NotEmpty", "length(trim(\"Address\")) > 0");
            });

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedOnAdd();

            builder.Property(e => e.ItineraryId).IsRequired();
            builder.Property(e => e.FromStopId).IsRequired();
            builder.Property(e => e.ToStopId).IsRequired();
            builder.Property(e => e.OperatorId).IsRequired();

            builder.Property(e => e.Title).HasMaxLength(200).IsRequired();
            builder.Property(e => e.Description).HasMaxLength(2000).IsRequired();
            builder.Property(e => e.PriceIndication).IsRequired();
            builder.Property(e => e.DetourDurationSeconds).IsRequired();

            builder.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasDefaultValue(ExperienceStatus.PENDING)
                .IsRequired();

            builder.Property(e => e.CreatedAt)
                .IsRequired()
                .HasConversion(UtcConverter);

            builder.Ignore(e => e.IsSelectableByTourist);

            // Location is an immutable value object (readonly struct): stored inline in the Experiences table.
            builder.ComplexProperty(e => e.Location, location =>
            {
                location.Property(l => l.Latitude).HasColumnName("Latitude").IsRequired();
                location.Property(l => l.Longitude).HasColumnName("Longitude").IsRequired();
                location.Property(l => l.Address).HasColumnName("Address").HasMaxLength(500).IsRequired();
            });

            builder.HasOne<Itinerary>()
                .WithMany()
                .HasForeignKey(e => e.ItineraryId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(e => e.FromStopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Stop>()
                .WithMany()
                .HasForeignKey(e => e.ToStopId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(e => e.ItineraryId);
            builder.HasIndex(e => new { e.ItineraryId, e.FromStopId, e.ToStopId });
            builder.HasIndex(e => e.Status);
        }
    }
}
