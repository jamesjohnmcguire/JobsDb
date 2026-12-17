/////////////////////////////////////////////////////////////////////////////
// <copyright file="LensaEmailParser.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;
using WebTools;

/// <summary>
/// Reads Lensa job alerts and resolves their posting identifiers.
/// </summary>
internal sealed class LensaEmailParser : IEmailJobParser
{
	private readonly Func<Uri, Task<Uri?>> resolveGateway;

	/// <summary>
	/// Initializes a new instance of the <see cref="LensaEmailParser"/> class.
	/// </summary>
	/// <param name="resolveGateway">Reads the first redirect.</param>
	internal LensaEmailParser(Func<Uri, Task<Uri?>>? resolveGateway = null)
	{
		this.resolveGateway = resolveGateway ?? ResolveGatewayAsync;
	}

	/// <inheritdoc/>
	public EmailParseResult Parse(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		List<EmailJobCandidate> candidates = [];
		HashSet<string> identifiers = new(StringComparer.Ordinal);
		int unresolved = 0;

		foreach (HtmlNode link in ReadCards(email))
		{
			Uri? address = ReadAddress(link);
			string? identifier = ReadIdentifier(address);
			unresolved += AddCandidate(
				link, identifier, email.SentOn, candidates, identifiers);
		}

		return CreateResult(candidates, unresolved);
	}

	/// <inheritdoc/>
	public async Task<EmailParseResult> ParseAsync(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		List<EmailJobCandidate> candidates = [];
		HashSet<string> identifiers = new(StringComparer.Ordinal);
		int unresolved = 0;

		foreach (HtmlNode link in ReadCards(email))
		{
			Uri? address = ReadAddress(link);
			string? identifier = ReadIdentifier(address);
			if (identifier == null && address != null && IsTracker(address))
			{
				Uri? gateway = await resolveGateway(address)
					.ConfigureAwait(false);
				identifier = ReadIdentifier(gateway);
			}

			unresolved += AddCandidate(
				link, identifier, email.SentOn, candidates, identifiers);
		}

		return CreateResult(candidates, unresolved);
	}

	private static int AddCandidate(
		HtmlNode link,
		string? identifier,
		DateTime sentOn,
		List<EmailJobCandidate> candidates,
		HashSet<string> identifiers)
	{
		EmailJobCandidate? candidate = null;
		if (identifier != null)
		{
			candidate = ReadCandidate(link, identifier, sentOn);
		}

		if (candidate == null)
		{
			return 1;
		}

		if (identifiers.Add(candidate.SourceJobId))
		{
			candidates.Add(candidate);
		}

		return 0;
	}

	private static EmailParseResult CreateResult(
		List<EmailJobCandidate> candidates, int unresolved)
	{
		EmailParseStatus status = EmailParseStatus.Parsed;
		IReadOnlyList<string> messages =
			["Lensa leads have no confirmed posting URLs."];
		if (unresolved > 0)
		{
			status = EmailParseStatus.NeedsReview;
			messages = [$"Could not resolve {unresolved} Lensa posting IDs."];
		}
		else if (candidates.Count == 0)
		{
			status = EmailParseStatus.Ignored;
			messages = ["No Lensa posting cards were found."];
		}

		bool isAggregate = status != EmailParseStatus.Ignored;
		EmailParseResult result =
			new EmailParseResult(status, isAggregate, candidates, messages);
		return result;
	}

	private static bool IsTracker(Uri address)
	{
		string host = address.IdnHost;
		bool matches = EmailTrackingLinks.IsHttpsLink(address, host) &&
			host switch
			{
				"email.lensa.com" => address.Segments.Length == 6,
				"email.mg1.lensa.com" or "email.mg2.lensa.com" or
					"email.mg3.lensa.com" => address.AbsolutePath.StartsWith(
						"/c/", StringComparison.Ordinal),
				"sg1email.lensa.com" or "sg2email.lensa.com" or
					"sg3email.lensa.com" => address.AbsolutePath == "/ls/click",
				_ => false
			};

		return matches;
	}

	private static Uri? ReadAddress(HtmlNode link)
	{
		string href = link.GetAttributeValue("href", string.Empty);
		string decoded = HtmlEntity.DeEntitize(href);
		Uri.TryCreate(decoded, UriKind.Absolute, out Uri? address);
		return address;
	}

	private static IEnumerable<HtmlNode> ReadCards(Email email)
	{
		HtmlDocument document = new();
		document.LoadHtml(email.HtmlBody ?? string.Empty);
		IEnumerable<HtmlNode> cards =
			document.DocumentNode.Descendants("a").Where(IsCard);
		return cards;
	}

	private static bool IsCard(HtmlNode anchor)
	{
		HtmlNode? table = anchor.Element("table");
		HtmlNode? heading = table?.Descendants("table").FirstOrDefault();
		HtmlNode? company = heading?.SelectSingleNode("./tr[1]/td[last()]");
		HtmlNode? title = heading?.SelectSingleNode("./tr[2]/td[last()]");
		return company != null && title != null &&
			!string.IsNullOrWhiteSpace(company.InnerText) &&
			!string.IsNullOrWhiteSpace(title.InnerText);
	}

	private static EmailJobCandidate? ReadCandidate(
		HtmlNode anchor, string identifier, DateTime sentOn)
	{
		HtmlNode? table = anchor.Element("table");
		HtmlNode? heading = table?.Descendants("table").FirstOrDefault();
		HtmlNode? companyCell = heading?.SelectSingleNode("./tr[1]/td[last()]");
		HtmlNode? titleCell = heading?.SelectSingleNode("./tr[2]/td[last()]");
		if (companyCell == null || titleCell == null)
		{
			return null;
		}

		HtmlNode? locationCell = table?.SelectSingleNode(
			"./tr[last()]/td/table/tr[1]/td");
		string company = HtmlText.Normalize(companyCell.InnerText);
		string title = HtmlText.Normalize(titleCell.InnerText);
		string? location = locationCell?.InnerText;
		if (location != null)
		{
			location = HtmlText.Normalize(location);
		}

		EmailJobCandidate candidate = new(
			"Lensa", identifier, null, title, company, location, sentOn, true);
		return candidate;
	}

	private static string? ReadIdentifier(Uri? gateway)
	{
		string? identifier = null;
		if (gateway != null &&
			EmailTrackingLinks.IsHttpsLink(gateway, "lensa.com") &&
			gateway.AbsolutePath.StartsWith("/cgw/", StringComparison.Ordinal))
		{
			string[]? values = HttpUtility.ParseQueryString(gateway.Query)
				.GetValues("jpsdbid");
			if (values is { Length: 1 } && values[0].Length == 64 &&
				values[0].All(char.IsAsciiLetterOrDigit))
			{
				identifier = values[0];
			}
		}

		return identifier;
	}

	private static async Task<Uri?> ResolveGatewayAsync(Uri address)
	{
		Uri? destination = null;
		using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
		HttpMethod method = HttpMethod.Head;
		if (address.AbsolutePath.StartsWith("/c/", StringComparison.Ordinal))
		{
			method = HttpMethod.Get;
		}

		try
		{
			IReadOnlyList<RedirectResponse> responses =
				await RedirectInspector.InspectAsync(
					address, method, cancellationToken: timeout.Token)
					.ConfigureAwait(false);
			destination = responses[0].Location;
		}
		catch (Exception exception) when
			(exception is HttpRequestException or
				OperationCanceledException)
		{
			// The import reports unresolved cards without logging their URLs.
		}

		return destination;
	}
}
