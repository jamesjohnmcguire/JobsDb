/////////////////////////////////////////////////////////////////////////////
// <copyright file="CredentialEncryption.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library;

using System;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Utility class for encrypting/decrypting credentials.
/// </summary>
public static class CredentialEncryption
{
	private static readonly byte[] Salt = Encoding.UTF8.GetBytes("JobsDb_Salt_2024_v1");

	/// <summary>
	/// Encrypt a plain text string using AES encryption.
	/// </summary>
	/// <param name="plainText">The plaintext credential to encrypt.</param>
	/// <param name="masterPassword">
	/// The password used to derive the encryption key.
	/// </param>
	/// <returns>
	/// The Base64-encoded ciphertext, or an empty string for empty input.
	/// </returns>
	public static string Encrypt(string plainText, string masterPassword)
	{
		if (string.IsNullOrEmpty(plainText))
		{
			return string.Empty;
		}

		using Aes aes = Aes.Create();
		SetLegacyKeyAndInitializationVector(aes, masterPassword);

		using ICryptoTransform encryptor = aes.CreateEncryptor();
		var plainBytes = Encoding.UTF8.GetBytes(plainText);
		var encryptedBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

		return Convert.ToBase64String(encryptedBytes);
	}

	/// <summary>
	/// Decrypt an encrypted string using AES encryption.
	/// </summary>
	/// <param name="encryptedText">
	/// The Base64-encoded credential to decrypt.
	/// </param>
	/// <param name="masterPassword">
	/// The password used to derive the encryption key.
	/// </param>
	/// <returns>
	/// The original credential, or an empty string for empty input.
	/// </returns>
	public static string Decrypt(string encryptedText, string masterPassword)
	{
		if (string.IsNullOrEmpty(encryptedText))
		{
			return string.Empty;
		}

		using Aes aes = Aes.Create();
		SetLegacyKeyAndInitializationVector(aes, masterPassword);

		using ICryptoTransform decryptor = aes.CreateDecryptor();
		var encryptedBytes = Convert.FromBase64String(encryptedText);
		var decryptedBytes = decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);

		return Encoding.UTF8.GetString(decryptedBytes);
	}

	private static void SetLegacyKeyAndInitializationVector(
		Aes aes, string masterPassword)
	{
		ArgumentNullException.ThrowIfNull(masterPassword);

		const int keySize = 32;
		const int vectorSize = 16;
		const int iterations = 10000;
		Span<byte> derivedBytes = stackalloc byte[keySize + vectorSize];

		try
		{
			// Match the byte order used by the original two GetBytes calls.
			Rfc2898DeriveBytes.Pbkdf2(
				masterPassword,
				Salt,
				derivedBytes,
				iterations,
				HashAlgorithmName.SHA256);

			Span<byte> key = derivedBytes.Slice(0, keySize);
			aes.SetKey(key);
			Span<byte> initializationVector = derivedBytes.Slice(keySize);

			aes.IV = initializationVector.ToArray();
		}
		finally
		{
			CryptographicOperations.ZeroMemory(derivedBytes);
		}
	}
}
