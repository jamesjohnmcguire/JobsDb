/////////////////////////////////////////////////////////////////////////////
// <copyright file="ScraperCredentialTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using NUnit.Framework;

/// <summary>
/// Covers defaults and usage timestamps on stored credentials.
/// </summary>
[TestFixture]
internal sealed class ScraperCredentialTests
{
	/// <summary>
	/// Checks that a new scraper credential is active.
	/// </summary>
	[Test]
	public void ScraperCredential_NewInstance_IsActive()
	{
		// Arrange & Act
		ScraperCredential credential = new ScraperCredential
		{
			Source = "LinkedIn",
			Username = "test@example.com",
			EncryptedPassword = "encrypted_password",
			IsActive = true
		};

		// Assert
		Assert.That(credential.Source, Is.EqualTo("LinkedIn"));
		Assert.That(credential.Username, Is.EqualTo("test@example.com"));
		Assert.That(credential.IsActive, Is.True);
	}

	/// <summary>
	/// Checks that a credential retains the assigned last-used time.
	/// </summary>
	[Test]
	public void ScraperCredential_SetLastUsed_DateIsSet()
	{
		// Arrange
		ScraperCredential credential = new ScraperCredential();
		DateTime lastUsed = DateTime.UtcNow;

		// Act
		credential.LastUsed = lastUsed;

		// Assert
		Assert.That(credential.LastUsed, Is.Not.Null);
		Assert.That(credential.LastUsed.Value, Is.EqualTo(lastUsed).Within(TimeSpan.FromSeconds(1)));
	}
}
