/////////////////////////////////////////////////////////////////////////////
// <copyright file="PostingInspector.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;

/// <summary>
/// Checks a known posting without starting an application.
/// </summary>
internal static class PostingInspector
{
	private static readonly HttpClient Client = new(new HttpClientHandler
	{
		AllowAutoRedirect = false,
		UseCookies = false,
		CheckCertificateRevocationList = true
	})
	{
		MaxResponseContentBufferSize = 1024 * 1024,
		Timeout = TimeSpan.FromSeconds(10)
	};

	/// <summary>
	/// Fetches and checks the given posting address.
	/// </summary>
	/// <param name="address">The saved posting address.</param>
	/// <param name="title">The expected job title.</param>
	/// <param name="company">The expected hiring company.</param>
	/// <param name="cancellationToken">Cancels the request.</param>
	/// <returns>The inspection outcome.</returns>
	internal static async Task<PostingInspection> InspectAsync(
		string? address,
		string? title,
		string? company,
		CancellationToken cancellationToken)
	{
		PostingInspection result = new(PostingInspectionStatus.NeedsReview);
		if (string.IsNullOrWhiteSpace(title) ||
			string.IsNullOrWhiteSpace(company) ||
			!Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) ||
			!IsWebAddress(uri))
		{
			return result;
		}

		try
		{
			using HttpResponseMessage response =
				await Client.GetAsync(uri, cancellationToken)
					.ConfigureAwait(false);
			result = await CheckResponseAsync(
				response, uri, title, company, cancellationToken)
				.ConfigureAwait(false);
		}
		catch (HttpRequestException)
		{
			// A request failure leaves the lead available for manual review.
		}
		catch (OperationCanceledException) when
			(!cancellationToken.IsCancellationRequested)
		{
			// The client timeout also leaves the lead available for review.
		}

		return result;
	}

	/// <summary>
	/// Classifies the response for the expected posting.
	/// </summary>
	/// <param name="response">The response to the posting request.</param>
	/// <param name="address">The requested posting address.</param>
	/// <param name="title">The expected title.</param>
	/// <param name="company">The expected hiring company.</param>
	/// <param name="cancellationToken">Cancels reading the response.</param>
	/// <returns>The inspection outcome.</returns>
	internal static async Task<PostingInspection> CheckResponseAsync(
		HttpResponseMessage response,
		Uri address,
		string title,
		string company,
		CancellationToken cancellationToken = default)
	{
		PostingInspectionStatus status = PostingInspectionStatus.NeedsReview;
		Uri? application = null;
		if (response.StatusCode is
			HttpStatusCode.NotFound or HttpStatusCode.Gone)
		{
			status = PostingInspectionStatus.Unavailable;
		}
		else if (response.IsSuccessStatusCode &&
			string.Equals(
				response.Content.Headers.ContentType?.MediaType,
				"text/html",
				StringComparison.OrdinalIgnoreCase))
		{
			string html = await response.Content.ReadAsStringAsync(
				cancellationToken).ConfigureAwait(false);
			application = FindApplication(html, address, title, company);
			if (application != null)
			{
				status = PostingInspectionStatus.MatchingPosting;
			}
		}

		PostingInspection result = new(
			status, application, response.StatusCode);
		return result;
	}

	private static Uri? FindApplication(
		string html, Uri address, string title, string company)
	{
		HtmlDocument document = new();
		document.LoadHtml(html);
		HtmlNode root = document.DocumentNode;
		HtmlNode? heading = root.Descendants("h1").FirstOrDefault();
		Uri? application = null;
		if (TextMatches(heading?.InnerText, title) &&
			HasMatchingPosting(root, title, company))
		{
			application = ReadApplicationLink(root, address);
		}

		return application;
	}

	private static bool HasMatchingPosting(
		HtmlNode root, string title, string company)
	{
		int postings = 0;
		bool matches = false;

		foreach (HtmlNode script in root.Descendants("script"))
		{
			string type = script.GetAttributeValue("type", string.Empty);
			if (!type.Equals(
				"application/ld+json", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			try
			{
				using JsonDocument data = JsonDocument.Parse(script.InnerText);
				CheckPostings(
					data.RootElement,
					title,
					company,
					ref postings,
					ref matches);
			}
			catch (JsonException)
			{
				// A malformed script supplies no evidence about the posting.
			}
		}

		return postings == 1 && matches;
	}

	private static void CheckPostings(
		JsonElement data,
		string title,
		string company,
		ref int postings,
		ref bool matches)
	{
		if (data.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement element in data.EnumerateArray())
			{
				CheckPostings(
					element, title, company, ref postings, ref matches);
			}
		}
		else if (data.ValueKind == JsonValueKind.Object)
		{
			if (ReadString(data, "@type") == "JobPosting")
			{
				postings++;
				if (data.TryGetProperty(
						"hiringOrganization", out JsonElement organization) &&
					TextMatches(ReadString(data, "title"), title) &&
					TextMatches(ReadString(organization, "name"), company))
				{
					matches = true;
				}
			}

			if (data.TryGetProperty("@graph", out JsonElement graph))
			{
				CheckPostings(graph, title, company, ref postings, ref matches);
			}
		}
	}

	private static string? ReadString(JsonElement element, string propertyName)
	{
		string? value = null;
		if (element.ValueKind == JsonValueKind.Object &&
			element.TryGetProperty(propertyName, out JsonElement property) &&
			property.ValueKind == JsonValueKind.String)
		{
			value = property.GetString();
		}

		return value;
	}

	private static Uri? ReadApplicationLink(HtmlNode root, Uri address)
	{
		Uri? application = null;
		foreach (HtmlNode link in root.Descendants("a"))
		{
			string label = HtmlText.Normalize(link.InnerText);
			if (!TextMatches(label, "Apply") &&
				!TextMatches(label, "Apply Now") &&
				!TextMatches(label, "Apply for this job"))
			{
				continue;
			}

			string href = link.GetAttributeValue("href", string.Empty);
			href = HtmlEntity.DeEntitize(href);
			if (href.Length > 0 && href[0] != '#' &&
				Uri.TryCreate(address, href, out Uri? destination) &&
				IsWebAddress(destination) &&
				!address.Equals(destination))
			{
				application = destination;
				break;
			}
		}

		return application;
	}

	private static bool TextMatches(string? value, string expected)
	{
		string normalized = HtmlText.Normalize(value);
		string expectedText = HtmlText.Normalize(expected);
		return normalized.Equals(
			expectedText, StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsWebAddress(Uri address)
	{
		return (address.Scheme == Uri.UriSchemeHttps ||
			address.Scheme == Uri.UriSchemeHttp) &&
			address.UserInfo.Length == 0;
	}
}
