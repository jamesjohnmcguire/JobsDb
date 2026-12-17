/////////////////////////////////////////////////////////////////////////////
// <copyright file="IEmailJobParser.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;

/// <summary>
/// Extracts listing candidates before database writes.
/// </summary>
public interface IEmailJobParser
{
	/// <summary>
	/// Recognizes a supported message template and extracts its listings.
	/// </summary>
	/// <param name="email">The source email, which is not modified.</param>
	/// <returns>Candidates, classification, and diagnostic messages.</returns>
	public EmailParseResult Parse(Email email);

	/// <summary>
	/// Extracts listings and resolves source identifiers when needed.
	/// </summary>
	/// <param name="email">The source email.</param>
	/// <returns>The result of parsing the message.</returns>
	public Task<EmailParseResult> ParseAsync(Email email)
	{
		EmailParseResult result = Parse(email);
		return Task.FromResult(result);
	}
}
