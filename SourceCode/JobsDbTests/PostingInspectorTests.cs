/////////////////////////////////////////////////////////////////////////////
// <copyright file="PostingInspectorTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Services;
using NUnit.Framework;

/// <summary>
/// Covers classification of known job addresses and their responses.
/// </summary>
internal sealed class PostingInspectorTests
{
	private const string Posting = """
		<h1>Software Engineer</h1>
		<script type="application/ld+json">
		{"@graph":[{"@type":"JobPosting","title":"Software Engineer",
		"hiringOrganization":{"name":"Acme"}}]}
		</script>
		<a href="/careers/123/apply">Apply Now</a>
		""";

	private static readonly Uri Address = new(
		"https://acme.example/careers/123");

	/// <summary>
	/// Returns the application address only for a matching job page.
	/// </summary>
	/// <returns>The completed test task.</returns>
	[Test]
	public static async Task CheckResponse_MatchesJobAndApplicationLink()
	{
		using HttpResponseMessage response = CreatePage(Posting);
		PostingInspection result = await PostingInspector.CheckResponseAsync(
			response, Address, "Software Engineer", "Acme")
			.ConfigureAwait(false);
		Uri expected = new(Address, "/careers/123/apply");

		Assert.That(result.Status, Is.EqualTo(
			PostingInspectionStatus.MatchingPosting));
		Assert.That(result.ApplicationUrl, Is.EqualTo(expected));
	}

	/// <summary>
	/// Flags search pages, unrelated jobs and placeholder application links.
	/// </summary>
	/// <param name="heading">The expected heading.</param>
	/// <param name="company">The expected company.</param>
	/// <param name="href">The application destination on the page.</param>
	/// <returns>The completed test task.</returns>
	[TestCase("Search Jobs", "Acme", "/apply")]
	[TestCase("Software Engineer", "Other Company", "/apply")]
	[TestCase("Software Engineer", "Acme", "#")]
	[TestCase("Software Engineer", "Acme", "javascript:void(0)")]
	public static async Task CheckResponse_RequiresEvidenceOfMatchingPosting(
		string heading, string company, string href)
	{
		string html = Posting.Replace(
			"<h1>Software Engineer</h1>",
			$"<h1>{heading}</h1>",
			StringComparison.Ordinal);
		html = html.Replace(
			"/careers/123/apply", href, StringComparison.Ordinal);
		using HttpResponseMessage response = CreatePage(html);
		PostingInspection result = await PostingInspector.CheckResponseAsync(
			response, Address, "Software Engineer", company)
			.ConfigureAwait(false);

		Assert.That(
			result.Status, Is.EqualTo(PostingInspectionStatus.NeedsReview));
		Assert.That(result.ApplicationUrl, Is.Null);
	}

	/// <summary>
	/// Distinguishes unavailable pages from redirects or denied requests.
	/// </summary>
	/// <param name="httpStatus">The server's response code.</param>
	/// <param name="expected">The expected inspection outcome.</param>
	/// <returns>The completed test task.</returns>
	[TestCase(HttpStatusCode.NotFound, PostingInspectionStatus.Unavailable)]
	[TestCase(HttpStatusCode.Gone, PostingInspectionStatus.Unavailable)]
	[TestCase(HttpStatusCode.Forbidden, PostingInspectionStatus.NeedsReview)]
	[TestCase(HttpStatusCode.Found, PostingInspectionStatus.NeedsReview)]
	public static async Task CheckResponse_ClassifiesHttpStatus(
		HttpStatusCode httpStatus, PostingInspectionStatus expected)
	{
		using HttpResponseMessage response = new(httpStatus);
		PostingInspection result = await PostingInspector.CheckResponseAsync(
			response, Address, "Software Engineer", "Acme")
			.ConfigureAwait(false);

		Assert.That(result.Status, Is.EqualTo(expected));
		Assert.That(result.ResponseStatusCode, Is.EqualTo(httpStatus));
	}

	/// <summary>
	/// Checks that leads without an address require manual review.
	/// </summary>
	/// <returns>The completed test task.</returns>
	[Test]
	public static async Task InspectPosting_RequiresAddress()
	{
		Job job = new();
		job.Title = "Software Engineer";
		job.Company = "Acme";
		PostingInspection result = await LibraryManager.InspectPostingAsync(job)
			.ConfigureAwait(false);

		Assert.That(
			result.Status, Is.EqualTo(PostingInspectionStatus.NeedsReview));
		Assert.That(result.ResponseStatusCode, Is.Null);
	}

	private static HttpResponseMessage CreatePage(string html)
	{
		HttpResponseMessage response = new(HttpStatusCode.OK);
		response.Content = new StringContent(html, Encoding.UTF8, "text/html");
		return response;
	}
}
