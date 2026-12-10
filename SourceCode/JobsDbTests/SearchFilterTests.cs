/////////////////////////////////////////////////////////////////////////////
// <copyright file="SearchFilterTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using DigitalZenWorks.JobsDb.Library.Scrapers;
using NUnit.Framework;

/// <summary>
/// Covers defaults and assigned values for saved search filters.
/// </summary>
[TestFixture]
internal sealed class SearchFilterTests
{
	/// <summary>
	/// Checks the active state and fields of a new search filter.
	/// </summary>
	[Test]
	public void SearchFilter_NewInstance_HasDefaultValues()
	{
		SearchFilter filter = new SearchFilter
		{
			Name = "Test filter",
			Keywords = "developer",
			Location = "Tokyo",
			Source = "Test"
		};

		Assert.That(filter.Id, Is.EqualTo(0));
		Assert.That(filter.IsActive, Is.False);
	}

	/// <summary>
	/// Checks that the saved filter retains the assigned criteria.
	/// </summary>
	[Test]
	public void SearchFilter_SetProperties_ValuesAreSet()
	{
		SearchFilter filter = new SearchFilter
		{
			Name = "Tokyo Developer Jobs",
			Keywords = "software developer",
			Location = "Tokyo, Japan",
			Source = "LinkedIn"
		};
		filter.IsActive = true;

		Assert.That(filter.Name, Is.EqualTo("Tokyo Developer Jobs"));
		Assert.That(filter.Keywords, Is.EqualTo("software developer"));
		Assert.That(filter.Location, Is.EqualTo("Tokyo, Japan"));
		Assert.That(filter.Source, Is.EqualTo("LinkedIn"));
		Assert.That(filter.IsActive, Is.True);
	}
}
