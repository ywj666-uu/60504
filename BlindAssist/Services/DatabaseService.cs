using BlindAssist.Models;
using Microsoft.Data.Sqlite;

namespace BlindAssist.Services;

public class DatabaseService
{
    private const string ConnectionString = "Data Source=blindassist.db";

    public async Task InitializeAsync()
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS CustomObjects (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                ChineseName TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS TrainingSamples (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomObjectId INTEGER NOT NULL,
                ImageData BLOB NOT NULL,
                BoundingBoxJson TEXT,
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (CustomObjectId) REFERENCES CustomObjects(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Embeddings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomObjectId INTEGER NOT NULL,
                TrainingSampleId INTEGER NOT NULL,
                FeatureVector BLOB NOT NULL,
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (CustomObjectId) REFERENCES CustomObjects(Id) ON DELETE CASCADE,
                FOREIGN KEY (TrainingSampleId) REFERENCES TrainingSamples(Id) ON DELETE CASCADE
            );";

        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<CustomObject>> GetAllObjectsAsync()
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, ChineseName, CreatedAt FROM CustomObjects ORDER BY CreatedAt DESC";

        var objects = new List<CustomObject>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            objects.Add(new CustomObject
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                ChineseName = reader.GetString(2),
                CreatedAt = DateTime.Parse(reader.GetString(3))
            });
        }

        return objects;
    }

    public async Task<int> InsertObjectAsync(CustomObject obj)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO CustomObjects (Name, ChineseName, CreatedAt)
            VALUES ($name, $chineseName, $createdAt);
            SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$name", obj.Name);
        command.Parameters.AddWithValue("$chineseName", obj.ChineseName);
        command.Parameters.AddWithValue("$createdAt", obj.CreatedAt.ToString("O"));

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task DeleteObjectAsync(int id)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM CustomObjects WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> InsertSampleAsync(TrainingSample sample)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO TrainingSamples (CustomObjectId, ImageData, BoundingBoxJson, CreatedAt)
            VALUES ($objectId, $imageData, $bboxJson, $createdAt);
            SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$objectId", sample.CustomObjectId);
        command.Parameters.AddWithValue("$imageData", sample.ImageData);
        command.Parameters.AddWithValue("$bboxJson", sample.BoundingBoxJson);
        command.Parameters.AddWithValue("$createdAt", sample.CreatedAt.ToString("O"));

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task InsertEmbeddingAsync(Embedding embedding)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO Embeddings (CustomObjectId, TrainingSampleId, FeatureVector, CreatedAt)
            VALUES ($objectId, $sampleId, $vector, $createdAt)";
        command.Parameters.AddWithValue("$objectId", embedding.CustomObjectId);
        command.Parameters.AddWithValue("$sampleId", embedding.TrainingSampleId);
        command.Parameters.AddWithValue("$vector", FloatArrayToBytes(embedding.FeatureVector));
        command.Parameters.AddWithValue("$createdAt", embedding.CreatedAt.ToString("O"));

        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<Embedding>> GetAllEmbeddingsAsync()
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, CustomObjectId, TrainingSampleId, FeatureVector, CreatedAt FROM Embeddings";

        var embeddings = new List<Embedding>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var vectorBytes = (byte[])reader.GetValue(3);
            embeddings.Add(new Embedding
            {
                Id = reader.GetInt32(0),
                CustomObjectId = reader.GetInt32(1),
                TrainingSampleId = reader.GetInt32(2),
                FeatureVector = BytesToFloatArray(vectorBytes),
                CreatedAt = DateTime.Parse(reader.GetString(4))
            });
        }

        return embeddings;
    }

    public async Task<int> GetSampleCountForObjectAsync(int objectId)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM TrainingSamples WHERE CustomObjectId = $id";
        command.Parameters.AddWithValue("$id", objectId);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<List<TrainingSample>> GetSamplesForObjectAsync(int objectId)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, CustomObjectId, ImageData, BoundingBoxJson, CreatedAt FROM TrainingSamples WHERE CustomObjectId = $id ORDER BY CreatedAt DESC";
        command.Parameters.AddWithValue("$id", objectId);

        var samples = new List<TrainingSample>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            samples.Add(new TrainingSample
            {
                Id = reader.GetInt32(0),
                CustomObjectId = reader.GetInt32(1),
                ImageData = (byte[])reader.GetValue(2),
                BoundingBoxJson = reader.IsDBNull(3) ? "" : reader.GetString(3),
                CreatedAt = DateTime.Parse(reader.GetString(4))
            });
        }

        return samples;
    }

    public async Task DeleteSampleAsync(int sampleId)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        // Delete associated embeddings first
        var cmd1 = connection.CreateCommand();
        cmd1.CommandText = "DELETE FROM Embeddings WHERE TrainingSampleId = $id";
        cmd1.Parameters.AddWithValue("$id", sampleId);
        await cmd1.ExecuteNonQueryAsync();

        // Delete the sample
        var cmd2 = connection.CreateCommand();
        cmd2.CommandText = "DELETE FROM TrainingSamples WHERE Id = $id";
        cmd2.Parameters.AddWithValue("$id", sampleId);
        await cmd2.ExecuteNonQueryAsync();
    }

    public async Task UpdateSampleBoundingBoxAsync(int sampleId, byte[] newImageData, string newBboxJson)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = @"
            UPDATE TrainingSamples SET ImageData = $imageData, BoundingBoxJson = $bboxJson
            WHERE Id = $id";
        command.Parameters.AddWithValue("$id", sampleId);
        command.Parameters.AddWithValue("$imageData", newImageData);
        command.Parameters.AddWithValue("$bboxJson", newBboxJson);
        await command.ExecuteNonQueryAsync();

        // Delete old embedding (will be re-extracted)
        var cmd2 = connection.CreateCommand();
        cmd2.CommandText = "DELETE FROM Embeddings WHERE TrainingSampleId = $id";
        cmd2.Parameters.AddWithValue("$id", sampleId);
        await cmd2.ExecuteNonQueryAsync();
    }

    private static byte[] FloatArrayToBytes(float[] array)
    {
        var bytes = new byte[array.Length * sizeof(float)];
        Buffer.BlockCopy(array, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    private static float[] BytesToFloatArray(byte[] bytes)
    {
        var array = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, array, 0, bytes.Length);
        return array;
    }
}
