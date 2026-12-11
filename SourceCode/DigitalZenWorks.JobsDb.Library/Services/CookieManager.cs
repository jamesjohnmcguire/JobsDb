/////////////////////////////////////////////////////////////////////////////
// <copyright file="CookieManager.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenQA.Selenium;
using Serilog;

/// <summary>
/// Manages browser cookies to persist login sessions
/// Saves cookies after successful login, loads them to avoid re-login.
/// </summary>
public class CookieManager
{
	private static readonly JsonSerializerOptions SerializationOptions =
		new JsonSerializerOptions
		{
			WriteIndented = true
		};

	private readonly string cookiesFolder;

	/// <summary>
	/// Initializes a new instance of the <see cref="CookieManager"/> class.
	/// </summary>
	public CookieManager()
		: this(GetDefaultCookiesFolder())
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="CookieManager"/> class.
	/// </summary>
	/// <param name="cookiesFolder">The directory for saved cookies.</param>
	internal CookieManager(string cookiesFolder)
	{
		this.cookiesFolder = cookiesFolder;
		Directory.CreateDirectory(cookiesFolder);
	}

	/// <summary>
	/// Save all cookies from the current browser session.
	/// </summary>
	/// <param name="driver">
	/// The browser session whose cookies are saved.
	/// </param>
	/// <param name="source">
	/// The source name used to identify the cookie file.
	/// </param>
	public void SaveCookies(IWebDriver driver, string source)
	{
		ArgumentNullException.ThrowIfNull(driver);
		ArgumentNullException.ThrowIfNull(source);

		try
		{
			ReadOnlyCollection<Cookie> cookies = driver.Manage().Cookies.AllCookies;
			List<CookieData> cookieList = cookies.Select(c => new CookieData
			{
				Name = c.Name,
				Value = c.Value,
				Domain = c.Domain,
				Path = c.Path,
				Expiry = c.Expiry,
				IsSecure = c.Secure,
				IsHttpOnly = c.IsHttpOnly,
				SameSite = c.SameSite
			}).ToList();

			string cookiePath = GetCookiePath(source);
			string json =
				JsonSerializer.Serialize(cookieList, SerializationOptions);

			File.WriteAllText(cookiePath, json);
			Log.Debug(
				"Saved {CookieCount} cookies for {Source}",
				cookieList.Count,
				source);
		}
		catch (Exception exception) when
			(exception is IOException or
				UnauthorizedAccessException or
				WebDriverException)
		{
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Warning(
				"Could not save cookies for {Source} ({ErrorType})",
				source,
				exceptionType);
		}
	}

	/// <summary>
	/// Load previously saved cookies into the browser.
	/// </summary>
	/// <param name="driver">
	/// The browser session to receive the saved cookies.
	/// </param>
	/// <param name="source">
	/// The source name used to identify the cookie file.
	/// </param>
	/// <returns>
	/// True if at least one cookie was loaded, otherwise false.
	/// </returns>
	public bool LoadCookies(IWebDriver driver, string source)
	{
		ArgumentNullException.ThrowIfNull(driver);
		ArgumentNullException.ThrowIfNull(source);

		try
		{
			string cookiePath = GetCookiePath(source);

			if (!File.Exists(cookiePath))
			{
				Log.Debug("No saved cookies found for {Source}", source);
				return false;
			}

			// Check if cookies are still valid (not expired)
			TimeSpan fileAge =
				DateTime.UtcNow - File.GetLastWriteTimeUtc(cookiePath);

			// Cookies older than 7 days are considered stale
			if (fileAge.TotalDays > 7)
			{
				Log.Debug("Removing stale cookies for {Source}", source);
				File.Delete(cookiePath);
				return false;
			}

			string json = File.ReadAllText(cookiePath);
			List<CookieData?>? cookieList =
				JsonSerializer.Deserialize<List<CookieData?>>(json);

			if (cookieList == null || cookieList.Count == 0)
			{
				Log.Debug("Saved cookie file is empty for {Source}", source);
				return false;
			}

			// Navigate to the domain first (required for cookie setting)
			CookieData? firstCookie = cookieList[0];
			string? savedDomain = firstCookie?.Domain;

			if (string.IsNullOrWhiteSpace(savedDomain))
			{
				Log.Warning("No saved cookie domain for {Source}", source);
				return false;
			}

			string domain = savedDomain.TrimStart('.');
			string baseUrl = $"https://{domain}";
			Uri cookieAddress = new Uri(baseUrl, UriKind.Absolute);
			INavigation navigation = driver.Navigate();
			navigation.GoToUrl(cookieAddress);

			int loadedCount = 0;
			foreach (CookieData? cookieData in cookieList)
			{
				if (cookieData?.Name == null || cookieData.Value == null)
				{
					continue;
				}

				try
				{
					// Skip expired cookies
					if (cookieData.Expiry.HasValue && cookieData.Expiry.Value < DateTime.UtcNow)
					{
						continue;
					}

					Cookie cookie = new Cookie(
						cookieData.Name,
						cookieData.Value,
						cookieData.Domain,
						cookieData.Path,
						cookieData.Expiry,
						cookieData.IsSecure,
						cookieData.IsHttpOnly,
						cookieData.SameSite);

					driver.Manage().Cookies.AddCookie(cookie);
					loadedCount++;
				}
				catch (Exception exception) when
					(exception is ArgumentException or
						WebDriverException)
				{
					// Continue when the browser rejects an individual cookie.
				}
			}

			Log.Debug(
				"Loaded {CookieCount} cookies for {Source}",
				loadedCount,
				source);
			return loadedCount > 0;
		}
		catch (Exception exception) when
			(exception is IOException or
				JsonException or
				UnauthorizedAccessException or
				UriFormatException or
				WebDriverException)
		{
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Warning(
				"Could not load cookies for {Source} ({ErrorType})",
				source,
				exceptionType);
			return false;
		}
	}

	/// <summary>
	/// Delete saved cookies for a source (forces re-login).
	/// </summary>
	/// <param name="source">
	/// The source name used to identify the cookie file.
	/// </param>
	public void ClearCookies(string source)
	{
		ArgumentNullException.ThrowIfNull(source);

		try
		{
			string cookiePath = GetCookiePath(source);
			if (File.Exists(cookiePath))
			{
				File.Delete(cookiePath);
				Log.Debug("Cleared cookies for {Source}", source);
			}
		}
		catch (Exception exception) when
			(exception is IOException or
				UnauthorizedAccessException)
		{
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Warning(
				"Could not clear cookies for {Source} ({ErrorType})",
				source,
				exceptionType);
		}
	}

	/// <summary>
	/// Check if we have valid saved cookies.
	/// </summary>
	/// <param name="source">
	/// The source name used to identify the cookie file.
	/// </param>
	/// <returns>
	/// True if the file exists and is no more than seven days old.
	/// </returns>
	public bool HasValidCookies(string source)
	{
		ArgumentNullException.ThrowIfNull(source);

		string cookiePath = GetCookiePath(source);
		if (!File.Exists(cookiePath))
		{
			return false;
		}

		TimeSpan fileAge = DateTime.UtcNow - File.GetLastWriteTimeUtc(cookiePath);
		return fileAge.TotalDays <= 7;
	}

	private static string GetDefaultCookiesFolder()
	{
		string applicationData = Environment.GetFolderPath(
			Environment.SpecialFolder.LocalApplicationData);
		return Path.Combine(applicationData, "JobsDb", "Cookies");
	}

	[SuppressMessage(
		"Globalization",
		"CA1308",
		Justification = "Keep existing lowercase cookie filenames.")]
	private string GetCookiePath(string source)
	{
		string sourceName = source.ToLowerInvariant();
		string fileName = $"{sourceName}_cookies.json";
		return Path.Combine(cookiesFolder, fileName);
	}

	/// <summary>
	/// Internal class to serialize/deserialize cookie data.
	/// </summary>
	private class CookieData
	{
		public string? Name { get; set; }

		public string? Value { get; set; }

		public string? Domain { get; set; }

		public string? Path { get; set; }

		public DateTime? Expiry { get; set; }

		public bool IsSecure { get; set; }

		public bool IsHttpOnly { get; set; }

		public string? SameSite { get; set; }
	}
}
