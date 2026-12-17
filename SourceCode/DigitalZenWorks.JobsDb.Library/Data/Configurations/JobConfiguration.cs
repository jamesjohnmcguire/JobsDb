/////////////////////////////////////////////////////////////////////////////
// <copyright file="JobConfiguration.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Data.Configurations;

using System;
using DigitalZenWorks.JobsDb.Library.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
/// EF Core configuration for the Job builder.
/// Auto-discovered and applied via ModelBuilder.ApplyConfigurationsFromAssembly.
/// </summary>
public class JobConfiguration : IEntityTypeConfiguration<Job>
{
	/// <inheritdoc/>
	public void Configure(EntityTypeBuilder<Job> builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		// Indexes for common query patterns
		builder.HasIndex(e => e.SourceJobId);
		builder.HasIndex(e => new { e.Source, e.SourceJobId }).IsUnique();
		builder.HasIndex(e => e.Status);
		builder.HasIndex(e => e.DatePosted);
		builder.HasIndex(e => e.IsArchived);
		builder.HasIndex(e => e.Company);
		builder.HasIndex(e => e.Location);

		// Enum stored as string for readability
		builder.Property(e => e.Status)
			.HasConversion<string>();

		// Default value for DateScraped
		builder.Property(e => e.DateScraped)
			.HasDefaultValueSql("datetime('now')");

		// Column constraints
		builder.Property(e => e.Title)
			.IsRequired()
			.HasMaxLength(500);

		builder.Property(e => e.Company)
			.IsRequired()
			.HasMaxLength(200);

		builder.Property(e => e.Source)
			.IsRequired()
			.HasMaxLength(50);

		builder.Property(e => e.SourceUrl)
			.HasField("sourceUrl")
			.UsePropertyAccessMode(PropertyAccessMode.Field)
			.IsRequired()
			.HasMaxLength(1000);

		builder.Property(e => e.SourceJobId)
			.IsRequired()
			.HasMaxLength(200);

		builder.Property(e => e.Location)
			.HasMaxLength(200);

		builder.Property(e => e.JobType)
			.HasMaxLength(50);

		builder.Property(e => e.RemoteType)
			.HasMaxLength(50);

		builder.Property(e => e.SalaryCurrency)
			.HasMaxLength(10);
	}
}
