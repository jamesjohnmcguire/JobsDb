/////////////////////////////////////////////////////////////////////////////
// <copyright file="AddJobEmailFreshness.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Migrations;

using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

/// <summary>
/// Adds import timestamps for posting summaries received by email.
/// </summary>
[DbContext(typeof(JobsDbContext))]
[Migration("20261215090000_AddJobEmailFreshness")]
public sealed class AddJobEmailFreshness : Migration
{
	/// <inheritdoc/>
	protected override void Up(MigrationBuilder migrationBuilder)
	{
		ArgumentNullException.ThrowIfNull(migrationBuilder);

		migrationBuilder.Sql(
			"""
			CREATE TABLE "JobEmailFreshness" (
				"jobId" INTEGER NOT NULL PRIMARY KEY,
				"sentOnUtcTicks" INTEGER NOT NULL,
				FOREIGN KEY ("jobId") REFERENCES "Jobs" ("id") ON DELETE CASCADE
			);
			""");
	}

	/// <inheritdoc/>
	protected override void Down(MigrationBuilder migrationBuilder)
	{
		ArgumentNullException.ThrowIfNull(migrationBuilder);

		migrationBuilder.DropTable("JobEmailFreshness");
	}
}
