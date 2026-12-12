/////////////////////////////////////////////////////////////////////////////
// <copyright file="ScraperCredentialConfiguration.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Data.Configurations;

using System;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
/// EF Core configuration for the ScraperCredential builder.
/// Auto-discovered and applied via ModelBuilder.ApplyConfigurationsFromAssembly.
/// </summary>
public class ScraperCredentialConfiguration : IEntityTypeConfiguration<ScraperCredential>
{
	/// <inheritdoc/>
	public void Configure(EntityTypeBuilder<ScraperCredential> builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.HasIndex(e => e.Source).IsUnique();

		builder.Property(e => e.IsActive)
			.HasDefaultValue(true);

		builder.Property(e => e.Source)
			.IsRequired()
			.HasMaxLength(50);

		builder.Property(e => e.Username)
			.IsRequired()
			.HasMaxLength(200);

		builder.Property(e => e.EncryptedPassword)
			.IsRequired();
	}
}
