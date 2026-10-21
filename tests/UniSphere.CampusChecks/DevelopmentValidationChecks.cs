using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UniSphere.Data;
using UniSphere.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using UniSphere.Services.Email;

#pragma warning disable EF1002 // Identifiers come from sys.tables and closing brackets are escaped.

// Opt-in diagnostics. Never print configuration values, server responses, or exception messages.
internal static class DevelopmentValidationChecks
{
    public static async Task RunAsync(bool applyMigration, bool smtpConnection, bool tlsOnly = false, bool sendSelfTest = false)
    {
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("UniSphere"))
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<ApplicationUser>(optional: true).AddEnvironmentVariables().Build();
        string[] required = ["ConnectionStrings:DefaultConnection", "Email:Provider", "Email:FromAddress", "Email:FromName",
            "Smtp:Host", "Smtp:Port", "Smtp:Username", "Smtp:Password", "Smtp:EnableSsl"];
        foreach (var key in required) Console.WriteLine($"{key}: {(string.IsNullOrWhiteSpace(config[key]) ? "MISSING" : "present")}");
        try
        {
            var configured = new SqlConnectionStringBuilder(config.GetConnectionString("DefaultConnection")) { ConnectTimeout = 10 };
            Console.WriteLine("Configured database kind: " + (configured.DataSource.Contains("localdb", StringComparison.OrdinalIgnoreCase) ? "LocalDB" : "SQL Server"));
            await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(configured.ConnectionString, o => o.CommandTimeout(20)).Options);
            await db.Database.OpenConnectionAsync();
            var tables = await Tables(db);
            Console.WriteLine("Development database connection: PASS");
            Console.WriteLine("Pending migrations: " + string.Join(", ", await db.Database.GetPendingMigrationsAsync()));
            foreach (var table in tables.Intersect(Removed))
                Console.WriteLine($"Obsolete table {table}: " + await db.Database.SqlQueryRaw<long>($"SELECT COUNT_BIG(*) AS Value FROM [dbo].[{table}]").SingleAsync() + " rows");
            var dependencies = await db.Database.SqlQueryRaw<string>("SELECT OBJECT_NAME(parent_object_id) + ' -> ' + OBJECT_NAME(referenced_object_id) AS Value FROM sys.foreign_keys WHERE OBJECT_NAME(parent_object_id) IN ('Trips','RouteStations','DriverProfiles','Buses','BusRoutes','Stations') OR OBJECT_NAME(referenced_object_id) IN ('Trips','RouteStations','DriverProfiles','Buses','BusRoutes','Stations') ORDER BY name").ToListAsync();
            foreach (var dependency in dependencies) Console.WriteLine("Reviewed foreign key: " + dependency);
            var retained = new Dictionary<string, long>();
            foreach (var table in tables.Where(t => !Removed.Contains(t) && t != "__EFMigrationsHistory"))
                retained[table] = await db.Database.SqlQueryRaw<long>($"SELECT COUNT_BIG(*) AS Value FROM [dbo].[{table.Replace("]", "]]")}] ").SingleAsync();
            if (applyMigration)
            {
                var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
                if (pending.Any(name => name != "20261020041050_RemoveTransportationModule"))
                    throw new InvalidOperationException("Unreviewed migration pending.");
                // This opt-in deployment helper only removes EMPTY obsolete tables.
                // Populated environments require a separate reviewed backup/deployment plan.
                foreach (var table in tables.Intersect(Removed))
                    if (await db.Database.SqlQueryRaw<long>($"SELECT COUNT_BIG(*) AS Value FROM [dbo].[{table}]").SingleAsync() != 0)
                        throw new InvalidOperationException("Obsolete table is not empty.");
                if (dependencies.Any(dependency => !Removed.Contains(dependency.Split(" -> ")[0])))
                    throw new InvalidOperationException("Unrelated table depends on obsolete schema.");
                await db.Database.MigrateAsync();
                foreach (var (table, count) in retained)
                {
                    var after = await db.Database.SqlQueryRaw<long>($"SELECT COUNT_BIG(*) AS Value FROM [dbo].[{table.Replace("]", "]]")}] ").SingleAsync();
                    if (after != count) throw new InvalidOperationException("Unrelated table row count changed.");
                }
                Console.WriteLine($"Migration applied: PASS; all {retained.Count} unrelated table row counts preserved.");
            }
            tables = await Tables(db);
            Console.WriteLine("Remaining obsolete tables: " + string.Join(", ", tables.Intersect(Removed)));
            Console.WriteLine("Required active tables present: " + new[] { "AspNetUsers", "EmailOtpChallenges", "Buildings", "CampusNodes", "CampusEdges", "CampusEntrances", "LostAndFoundItems" }.All(tables.Contains));
            Console.WriteLine("Remaining foreign keys to obsolete tables: " + await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.foreign_keys WHERE OBJECT_NAME(referenced_object_id) IN ('Trips','RouteStations','DriverProfiles','Buses','BusRoutes','Stations')").SingleAsync());
        }
        catch (Exception e)
        {
            var sql = e as SqlException ?? e.InnerException as SqlException;
            Console.WriteLine("Development database validation: FAIL (" + e.GetType().Name + "; SQL error " + sql?.Number + ")"); Environment.ExitCode = 1;
        }
        if (!smtpConnection) return;
        if (required.Where(k => k.StartsWith("Smtp:")).Any(k => string.IsNullOrWhiteSpace(config[k])))
        { Console.WriteLine("SMTP connection validation: BLOCKED by missing configuration."); Environment.ExitCode = 1; return; }
        var smtpStage = "configuration";
        var smtpWatch = Stopwatch.StartNew();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var token = timeout.Token;
            if (config["Smtp:EnableSsl"] != "True" && config["Smtp:EnableSsl"] != "true") throw new InvalidOperationException();
            var port = int.Parse(config["Smtp:Port"]!);
            if (port is not (465 or 587)) throw new InvalidOperationException();
            using var client = new TcpClient();
            smtpStage = "connect";
            await client.ConnectAsync(config["Smtp:Host"]!, port, token);
            var stream = client.GetStream();
            async Task<int> Reply(StreamReader reader)
            {
                string? line; int status;
                do { line = await reader.ReadLineAsync(token); if (line == null || line.Length < 3) throw new IOException(); status = int.Parse(line[..3]); }
                while (line.Length > 3 && line[3] == '-');
                return status;
            }
            async Task Command(StreamWriter writer, string command) { await writer.WriteLineAsync(command.AsMemory(), token); await writer.FlushAsync(token); }
            if (port == 587)
            {
                using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
                using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n" };
                smtpStage = "greeting";
                if (await Reply(reader) != 220) throw new IOException();
                smtpStage = "EHLO";
                await Command(writer, "EHLO unisphere.local"); if (await Reply(reader) != 250) throw new IOException();
                smtpStage = "STARTTLS command";
                await Command(writer, "STARTTLS"); if (await Reply(reader) != 220) throw new IOException();
            }
            using var tls = new SslStream(stream);
            smtpStage = "TLS handshake";
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = config["Smtp:Host"]! }, token);
            using var secureReader = new StreamReader(tls, Encoding.ASCII, false, 1024, leaveOpen: true);
            using var secureWriter = new StreamWriter(tls, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n" };
            if (port == 465)
            {
                smtpStage = "greeting";
                if (await Reply(secureReader) != 220) throw new IOException();
            }
            smtpStage = "secure EHLO";
            await Command(secureWriter, "EHLO unisphere.local"); if (await Reply(secureReader) != 250) throw new IOException();
            if (tlsOnly)
            {
                await Command(secureWriter, "QUIT");
                Console.WriteLine("SMTP TCP/TLS/certificate: PASS. No credentials transmitted; no email sent.");
                return;
            }
            smtpStage = "authentication";
            await Command(secureWriter, "AUTH LOGIN"); if (await Reply(secureReader) != 334) throw new IOException();
            await Command(secureWriter, Convert.ToBase64String(Encoding.UTF8.GetBytes(config["Smtp:Username"]!)));
            if (await Reply(secureReader) != 334) throw new IOException();
            await Command(secureWriter, Convert.ToBase64String(Encoding.UTF8.GetBytes(config["Smtp:Password"]!)));
            if (await Reply(secureReader) != 235) { Console.WriteLine("SMTP authentication: FAIL (credentials rejected)"); Environment.ExitCode = 1; return; }
            await Command(secureWriter, "QUIT");
            Console.WriteLine("SMTP TCP/TLS/certificate/authentication: PASS. No email sent.");
            if (sendSelfTest)
            {
                using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole().SetMinimumLevel(LogLevel.Information));
                var sender = new SmtpEmailSender(Options.Create(config.GetSection("Email").Get<EmailOptions>()!),
                    Options.Create(config.GetSection("Smtp").Get<SmtpOptions>()!), loggerFactory.CreateLogger<SmtpEmailSender>());
                var accepted = await sender.SendAsync(config["Email:FromAddress"]!, "UniSphere SMTP delivery check",
                    "<p>UniSphere SMTP delivery check. No OTP.</p>", "UniSphere SMTP delivery check. No OTP.");
                Console.WriteLine(accepted ? "SMTP self-addressed test: ACCEPTED by server; inbox arrival unverified." :
                    "SMTP self-addressed test: FAILED; inbox arrival unverified.");
                if (!accepted) Environment.ExitCode = 1;
            }
        }
        catch (Exception e) { Console.WriteLine($"SMTP connection validation: FAIL ({e.GetType().Name}; stage={smtpStage}; elapsed={smtpWatch.ElapsedMilliseconds}ms). No email sent."); Environment.ExitCode = 1; }
    }
    private static readonly string[] Removed = ["Trips", "RouteStations", "DriverProfiles", "Buses", "BusRoutes", "Stations"];
    private static Task<List<string>> Tables(ApplicationDbContext db) => db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo') ORDER BY name").ToListAsync();
}
