/////////////////////////////////////////////////////////////////////////////
// <copyright file="CookieManagerTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System.IO;
using DigitalZenWorks.JobsDb.Library.Services;
using Moq;
using NUnit.Framework;
using OpenQA.Selenium;

/// <summary>
/// Covers file-based cookie checks and deletion.
/// </summary>
[TestFixture]
internal sealed class CookieManagerTests
{
	private CookieManager cookieManager;
	private string testCookiesPath;

	/// <summary>
	/// Creates the cookie manager and locates its storage directory.
	/// </summary>
	[SetUp]
	public void SetUp()
	{
		DirectoryInfo testDirectory =
			Directory.CreateTempSubdirectory("jobsdb-cookies-");
		testCookiesPath = testDirectory.FullName;
		cookieManager = new CookieManager(testCookiesPath);
	}

	/// <summary>
	/// Removes cookie files written by the tests.
	/// </summary>
	[TearDown]
	public void TearDown()
	{
		Directory.Delete(testCookiesPath, recursive: true);
	}

	/// <summary>
	/// Checks that clearing an unknown source does not throw.
	/// </summary>
	[Test]
	public void ClearCookies_NonExistentSource_DoesNotThrow()
	{
		// Act & Assert
		Assert.DoesNotThrow(() => cookieManager.ClearCookies("NonExistent"));
	}

	/// <summary>
	/// Checks that a missing cookie file is reported as unavailable.
	/// </summary>
	[Test]
	public void HasValidCookies_NonExistentSource_ReturnsFalse()
	{
		// Act
		var result = cookieManager.HasValidCookies("NonExistent");

		// Assert
		Assert.That(result, Is.False);
	}

	/// <summary>
	/// Checks that clearing a known source removes its cookie file.
	/// </summary>
	[Test]
	[SetCulture("tr-TR")]
	public void ClearCookies_ExistingCookies_RemovesFile()
	{
		// Arrange
		const string source = "LINKEDIN";
		string cookiePath = Path.Combine(
			testCookiesPath, "linkedin_cookies.json");
		File.WriteAllText(cookiePath, "[]");

		// Act
		cookieManager.ClearCookies(source);

		// Assert
		Assert.That(File.Exists(cookiePath), Is.False);
	}

	/// <summary>
	/// Checks that a cookie file without a domain cannot trigger navigation.
	/// </summary>
	[Test]
	public void LoadCookies_MissingDomain_DoesNotNavigate()
	{
		string cookiePath = Path.Combine(testCookiesPath, "test_cookies.json");
		const string cookieJson = """[{"Name":"session","Value":"test"}]""";
		File.WriteAllText(cookiePath, cookieJson);
		Mock<IWebDriver> driver = new Mock<IWebDriver>();

		bool loaded = cookieManager.LoadCookies(driver.Object, "Test");

		Assert.That(loaded, Is.False);
		driver.Verify(browser => browser.Navigate(), Times.Never);
	}
}
