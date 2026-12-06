using Microsoft.EntityFrameworkCore;
using NetPad.Apps.Data.EntityFrameworkCore;

namespace NetPad.Apps.Common.Tests.Data.EntityFrameworkCore;

public class DatabaseContextTests
{
    private static DatabaseContext CreateUnreachableDatabaseContext()
    {
        var missingFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "missing.db");
        return DatabaseContext.Create(options => options.UseSqlite($"Data Source={missingFile};Mode=ReadOnly"));
    }

    [Fact]
    public async Task TestConnectionAsync_FailsWithTheExplanationOfTheError()
    {
        await using var context = CreateUnreachableDatabaseContext();

        var result = await context.TestConnectionAsync(_ => "explained");

        Assert.False(result.Success);
        Assert.Equal("explained", result.Message);
    }

    [Fact]
    public async Task TestConnectionAsync_FailsWithTheErrorsOwnMessage_WhenNothingExplainsIt()
    {
        await using var context = CreateUnreachableDatabaseContext();

        Exception? error = null;

        var result = await context.TestConnectionAsync(ex =>
        {
            error = ex;
            return null;
        });

        Assert.False(result.Success);
        Assert.NotNull(error);
        Assert.Equal(error.Message, result.Message);
    }
}
