using System.Collections.Concurrent;
using Microsoft.Data.SqlClient;

// Test-only observer. Collects wait categories and blocker IDs, never SQL text or values.
internal sealed class SqlWaitSampler : IAsyncDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly SqlConnection connection;
    private Task sampling = Task.CompletedTask;
    public ConcurrentDictionary<string, int> Counts { get; } = new();
    private SqlWaitSampler(SqlConnection connection) => this.connection = connection;
    public static async Task<SqlWaitSampler> StartAsync(string source, int session)
    {
        var observer = new SqlWaitSampler(new(source));
        await observer.connection.OpenAsync();
        observer.sampling = observer.SampleAsync(session);
        return observer;
    }
    private async Task SampleAsync(int session)
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT COALESCE(wait_type, 'RUNNING'), blocking_session_id FROM sys.dm_exec_requests WHERE session_id = @session";
                command.Parameters.AddWithValue("@session", session);
                using var reader = await command.ExecuteReaderAsync(stop.Token);
                while (await reader.ReadAsync(stop.Token))
                    Counts.AddOrUpdate(reader.GetString(0) + ":blocker=" + Convert.ToInt32(reader.GetValue(1)), 1, (_, count) => count + 1);
                await Task.Delay(100, stop.Token);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
    public async Task StopAsync() { stop.Cancel(); await sampling; }
    public async ValueTask DisposeAsync() { await StopAsync(); await connection.DisposeAsync(); stop.Dispose(); }
}
