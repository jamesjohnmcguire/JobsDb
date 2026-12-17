/////////////////////////////////////////////////////////////////////////////
// <copyright file="EmailTrackingLinks.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using HtmlAgilityPack;

/// <summary>
/// Decodes destinations embedded in supported email tracking links.
/// </summary>
internal static class EmailTrackingLinks
{
	/// <summary>
	/// Decodes a CL0 link with an HTTPS destination on the expected host.
	/// </summary>
	/// <param name="anchor">The email link element.</param>
	/// <param name="trackingHost">The expected tracking host.</param>
	/// <param name="destinationHost">The expected destination host.</param>
	/// <returns>The decoded address when both hosts match.</returns>
	internal static Uri? ReadCl0Destination(
		HtmlNode anchor, string trackingHost, string destinationHost)
	{
		string href = anchor.GetAttributeValue("href", string.Empty);
		string target = HtmlEntity.DeEntitize(href);
		Uri? destination = null;

		if (Uri.TryCreate(target, UriKind.Absolute, out Uri? link) &&
			IsHttpsLink(link, trackingHost) &&
			link.AbsolutePath.StartsWith("/CL0/", StringComparison.Ordinal))
		{
			string[] segments = link.AbsolutePath.Split('/');
			string decoded = Uri.UnescapeDataString(segments[2]);
			if (Uri.TryCreate(decoded, UriKind.Absolute, out Uri? address) &&
				IsHttpsLink(address, destinationHost))
			{
				destination = address;
			}
		}

		return destination;
	}

	/// <summary>
	/// Checks whether a URL uses HTTPS on the expected host.
	/// </summary>
	/// <param name="address">The address to check.</param>
	/// <param name="host">The expected DNS host.</param>
	/// <returns>Whether the address uses the expected origin.</returns>
	internal static bool IsHttpsLink(Uri address, string host)
	{
		bool matches = address.Scheme == Uri.UriSchemeHttps &&
			address.IsDefaultPort && address.UserInfo.Length == 0 &&
			address.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
		return matches;
	}
}
