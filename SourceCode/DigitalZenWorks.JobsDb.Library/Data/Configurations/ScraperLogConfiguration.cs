/////////////////////////////////////////////////////////////////////////////
// <copyright file="ScraperLogConfiguration.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Data.Configurations;

using System;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
/// EF Core configuration for the ScraperLog builder.
/// Auto-discovered and applied via ModelBuilder.ApplyConfigurationsFromAssembly.
/// </summary>
public class ScraperLogConfiguration : IEntityTypeConfiguration<ScraperLog>
{
	/// <inheritdoc/>
	public void Configure(EntityTypeBuilder<ScraperLog> builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.HasIndex(e => e.Timestamp);
		builder.HasIndex(e => e.Source);
		builder.HasIndex(e => e.Success);

		builder.Property(e => e.Source)
			.IsRequired()
			.HasMaxLength(50);

		builder.Property(e => e.Timestamp)
			.HasDefaultValueSql("datetime('now')");
	}
}
