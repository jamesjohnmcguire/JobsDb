/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevPostingLinksTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using HtmlAgilityPack;
using NUnit.Framework;

/// <summary>
/// Covers stable posting identity for the TokyoDev listing structure.
/// </summary>
[TestFixture]
internal sealed class TokyoDevPostingLinksTests
{
	/// <summary>
	/// Canonicalizes repeated links without confusing them with company links.
	/// </summary>
	[Test]
	public void FindPosting_CanonicalizesRepeatedJobLinks()
	{
		HtmlDocument document = ReadHtml(
			"<article><h2><a href='/companies/acme'>Acme</a></h2>" +
			"<a href='/companies/acme/jobs/developer?source=alert'>Role</a>" +
			"<a href='https://tokyodev.com/companies/acme/jobs/" +
			"developer/#top'>" +
			"Role</a></article>");

		Uri? posting = TokyoDevPostingLinks.FindPosting(document.DocumentNode);

		const string expected =
			"https://www.tokyodev.com/companies/acme/jobs/developer";
		Assert.That(posting?.AbsoluteUri, Is.EqualTo(expected));
	}

	/// <summary>
	/// Verifies that title slugs can be reused by different companies.
	/// </summary>
	[Test]
	public void FindPosting_UsesCompanyQualifiedPath()
	{
		HtmlDocument document = ReadHtml(
			"<a href='/companies/acme/jobs/developer'>First</a>" +
			"<a href='/companies/other/jobs/developer'>Second</a>");

		Uri? first = TokyoDevPostingLinks.FindPosting(
			document.DocumentNode.ChildNodes[0]);
		Uri? second = TokyoDevPostingLinks.FindPosting(
			document.DocumentNode.ChildNodes[1]);

		Assert.That(
			first?.AbsolutePath, Is.EqualTo("/companies/acme/jobs/developer"));
		Assert.That(
			second?.AbsolutePath, Is.EqualTo("/companies/other/jobs/developer"));
		Uri? ambiguous = TokyoDevPostingLinks.FindPosting(document.DocumentNode);
		Assert.That(ambiguous, Is.Null);
	}

	/// <summary>
	/// Rejects nonposting and off-site links.
	/// </summary>
	/// <param name="href">The link in the listing fixture.</param>
	[TestCase("/jobs")]
	[TestCase("/companies/acme")]
	[TestCase("/companies/acme/jobs/developer/apply")]
	[TestCase("https://tokyodev.com.example.org/companies/acme/jobs/developer")]
	[TestCase("http://www.tokyodev.com/companies/acme/jobs/developer")]
	public void FindPosting_RejectsUnexpectedLinks(string href)
	{
		HtmlDocument document = ReadHtml("<a href='" + href + "'>Link</a>");

		Uri? posting = TokyoDevPostingLinks.FindPosting(document.DocumentNode);

		Assert.That(posting, Is.Null);
	}

	private static HtmlDocument ReadHtml(string html)
	{
		HtmlDocument document = new HtmlDocument();
		document.LoadHtml(html);
		return document;
	}
}
