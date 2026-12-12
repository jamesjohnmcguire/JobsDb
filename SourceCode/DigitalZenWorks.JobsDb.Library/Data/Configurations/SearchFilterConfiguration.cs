/////////////////////////////////////////////////////////////////////////////
// <copyright file="SearchFilterConfiguration.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Data.Configurations;

using System;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
/// Maps the SearchFilter entity in EF Core.
/// Auto-discovered and applied via ModelBuilder.ApplyConfigurationsFromAssembly.
/// </summary>
public class SearchFilterConfiguration : IEntityTypeConfiguration<SearchFilter>
{
	/// <inheritdoc/>
	public void Configure(EntityTypeBuilder<SearchFilter> builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.HasIndex(e => e.IsActive);
		builder.HasIndex(e => e.Name);

		builder.Property(e => e.IsActive)
			.HasDefaultValue(true);

		builder.Property(e => e.CreatedDate)
			.HasDefaultValueSql("datetime('now')");

		builder.Property(e => e.Name)
			.IsRequired()
			.HasMaxLength(100);

		builder.Property(e => e.Source)
			.HasMaxLength(50);

		builder.Property(e => e.Keywords)
			.HasMaxLength(500);

		builder.Property(e => e.Location)
			.HasMaxLength(200);
	}
}
