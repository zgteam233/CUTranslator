using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using System.Data.SQLite;

namespace CUTranslator.Translation
{
    public class TranslationDatabase
    {
        private readonly string _databasePath;
        private readonly object _syncRoot = new object();

        private bool _initialized;

        public TranslationDatabase(string databasePath)
        {
            _databasePath = databasePath;
        }

        public void Initialize()
        {
            lock (_syncRoot)
            {
                if (_initialized)
                    return;

                string directory = Path.GetDirectoryName(_databasePath);

                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                using (var connection = OpenConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
                        CREATE TABLE IF NOT EXISTS Translations (
                            CacheKey TEXT PRIMARY KEY,
                            SourceText TEXT NOT NULL,
                            TranslatedText TEXT NOT NULL,
                            SourceLanguage TEXT NOT NULL,
                            TargetLanguage TEXT NOT NULL,
                            Provider TEXT NOT NULL,
                            Model TEXT NOT NULL,
                            CreatedAt TEXT NOT NULL
                        );

                        CREATE INDEX IF NOT EXISTS IX_Translations_CreatedAt
                        ON Translations (CreatedAt);
                    ";

                    command.ExecuteNonQuery();
                }

                _initialized = true;
            }
        }

        public string TryGetTranslation(
            string sourceText,
            string sourceLanguage,
            string targetLanguage,
            string provider,
            string model)
        {
            EnsureInitialized();

            string cacheKey = GenerateCacheKey(
                sourceText,
                sourceLanguage,
                targetLanguage,
                provider,
                model
            );

            lock (_syncRoot)
            {
                using (var connection = OpenConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
                        SELECT TranslatedText
                        FROM Translations
                        WHERE CacheKey = @CacheKey;
                    ";

                    command.Parameters.AddWithValue("@CacheKey", cacheKey);

                    object result = command.ExecuteScalar();

                    if (result == null || result == DBNull.Value)
                        return null;

                    return Convert.ToString(result);
                }
            }
        }

        public void SaveTranslation(
            string sourceText,
            string translatedText,
            string sourceLanguage,
            string targetLanguage,
            string provider,
            string model)
        {
            EnsureInitialized();

            string cacheKey = GenerateCacheKey(
                sourceText,
                sourceLanguage,
                targetLanguage,
                provider,
                model
            );

            lock (_syncRoot)
            {
                using (var connection = OpenConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
                        INSERT OR REPLACE INTO Translations (
                            CacheKey,
                            SourceText,
                            TranslatedText,
                            SourceLanguage,
                            TargetLanguage,
                            Provider,
                            Model,
                            CreatedAt
                        )
                        VALUES (
                            @CacheKey,
                            @SourceText,
                            @TranslatedText,
                            @SourceLanguage,
                            @TargetLanguage,
                            @Provider,
                            @Model,
                            @CreatedAt
                        );
                    ";

                    command.Parameters.AddWithValue("@CacheKey", cacheKey);
                    command.Parameters.AddWithValue("@SourceText", sourceText);
                    command.Parameters.AddWithValue("@TranslatedText", translatedText);
                    command.Parameters.AddWithValue("@SourceLanguage", sourceLanguage);
                    command.Parameters.AddWithValue("@TargetLanguage", targetLanguage);
                    command.Parameters.AddWithValue("@Provider", provider);
                    command.Parameters.AddWithValue("@Model", model);
                    command.Parameters.AddWithValue(
                        "@CreatedAt",
                        DateTime.UtcNow.ToString("o")
                    );

                    command.ExecuteNonQuery();
                }
            }
        }

        private SQLiteConnection OpenConnection()
        {
            var connection = new SQLiteConnection(
                "Data Source=" + _databasePath + ";Version=3;"
            );

            connection.Open();

            return connection;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
                Initialize();
        }

        private static string GenerateCacheKey(
            string sourceText,
            string sourceLanguage,
            string targetLanguage,
            string provider,
            string model)
        {
            var builder = new StringBuilder();

            AppendPart(builder, sourceText);
            AppendPart(builder, sourceLanguage);
            AppendPart(builder, targetLanguage);
            AppendPart(builder, provider);
            AppendPart(builder, model);

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(builder.ToString());
                byte[] hash = sha256.ComputeHash(bytes);

                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private static void AppendPart(StringBuilder builder, string value)
        {
            value = value ?? string.Empty;

            builder.Append(value.Length);
            builder.Append(':');
            builder.Append(value);
        }
    }
}
