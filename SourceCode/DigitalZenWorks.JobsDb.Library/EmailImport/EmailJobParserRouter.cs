/////////////////////////////////////////////////////////////////////////////
// <copyright file="EmailJobParserRouter.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;

/// <summary>
/// Selects the job parser registered for an email's sender.
/// </summary>
internal sealed class EmailJobParserRouter : IEmailJobParser
{
	private static readonly IReadOnlyList<string> UnsupportedSenderMessages =
		Array.AsReadOnly<string>(
			["No job parser is registered for this sender."]);

	private readonly Dictionary<string, IEmailJobParser> parsersBySender;

	/// <summary>
	/// Initializes a new instance of the <see cref="EmailJobParserRouter"/>
	/// class.
	/// </summary>
	/// <param name="parsersBySender">Parsers by sender address.</param>
	internal EmailJobParserRouter(
		IReadOnlyDictionary<string, IEmailJobParser> parsersBySender)
	{
		this.parsersBySender = new Dictionary<string, IEmailJobParser>(
			parsersBySender, StringComparer.OrdinalIgnoreCase);
	}

	/// <inheritdoc/>
	public EmailParseResult Parse(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		if (parsersBySender.TryGetValue(
			email.SenderAddress, out IEmailJobParser? parser))
		{
			return parser.Parse(email);
		}

		return new EmailParseResult(
			EmailParseStatus.Ignored,
			false,
			Array.Empty<EmailJobCandidate>(),
			UnsupportedSenderMessages);
	}

	/// <inheritdoc/>
	public Task<EmailParseResult> ParseAsync(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		if (parsersBySender.TryGetValue(
			email.SenderAddress, out IEmailJobParser? parser))
		{
			return parser.ParseAsync(email);
		}

		EmailParseResult result = Parse(email);
		return Task.FromResult(result);
	}
}
