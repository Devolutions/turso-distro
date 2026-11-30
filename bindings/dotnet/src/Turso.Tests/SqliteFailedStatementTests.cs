using AwesomeAssertions;
using Turso.Data.Sqlite;

namespace Turso.Tests;

public class SqliteFailedStatementTests
{
    [Test]
    public void FailedStatementIsNotLeftToTheFinalizer()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE t(id INTEGER PRIMARY KEY)");
        connection.ExecuteNonQuery("INSERT INTO t(id) VALUES (1)");

        for (var round = 0; round < 40; round++)
        {
            Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("INSERT INTO t(id) VALUES (1)"));
            Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("INSERT INTO t(id) VALUES (2); INSERT INTO t(id) VALUES (1)"));
            connection.ExecuteNonQuery("DELETE FROM t WHERE id = 2");

            var collection = Task.Run(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            });

            for (var read = 0; read < 60; read++)
                connection.ExecuteScalar<long>("SELECT count(*) FROM t").Should().Be(1);

            collection.Wait();
        }
    }

    [Test]
    public void FailedLaterStatementOfAReaderIsNotLeftToTheFinalizer()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE t(id INTEGER PRIMARY KEY)");
        connection.ExecuteNonQuery("INSERT INTO t(id) VALUES (1)");

        for (var round = 0; round < 40; round++)
        {
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT id FROM t; INSERT INTO t(id) VALUES (1)";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                }

                Assert.Throws<SqliteException>(() => reader.NextResult());
            }

            var collection = Task.Run(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            });

            for (var read = 0; read < 60; read++)
                connection.ExecuteScalar<long>("SELECT count(*) FROM t").Should().Be(1);

            collection.Wait();
        }
    }
}
