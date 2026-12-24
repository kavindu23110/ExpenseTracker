// Starts the API for end-to-end tests on its own empty database, so tests never touch real bills.
// The database is dropped first, and the API is built into its own folder so a running dev API's locked files don't matter.
import { execFileSync, spawn } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const group = process.env.E2E_GROUP ?? "";
const out = path.join(root, ".e2e", `api${group}`);
const port = process.env.E2E_API_PORT ?? "5300";
const db = `ExpenseTracker_E2E${group}`;

execFileSync("sqlcmd", ["-S", "localhost", "-E", "-C", "-b", "-Q",
  // Organizations registered by the tests have databases named after this one.
  `DECLARE @sql nvarchar(max) = N''; SELECT @sql += N'ALTER DATABASE ' + QUOTENAME(name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(name) + N';' FROM sys.databases WHERE name = '${db}' OR name LIKE '${db.replaceAll("_", "[_]")}[_]____________'; EXEC(@sql)`], { stdio: "inherit" });
execFileSync("dotnet", ["build", path.join(root, "backend", "ExpenseTracker.Api"), "-o", out, "--nologo", "-v", "q"], { stdio: "inherit" });

const api = spawn("dotnet", [path.join(out, "ExpenseTracker.Api.dll")], {
  cwd: out,
  stdio: "inherit",
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: "Development",
    ASPNETCORE_URLS: `http://localhost:${port}`,
    ConnectionStrings__Default: `Server=localhost;Database=${db};Integrated Security=true;TrustServerCertificate=true`,
    // The tests sign in far more often than people do.
    Auth__AttemptsPerMinute: "200",
    Organizations__Max: "4",
    // Never reads bills with a developer's own Claude plan.
    Claude__UseCli: "false",
    // Card payments go to a pretend company, whose secret the tests know.
    PayHere__MerchantId: "e2e-merchant",
    PayHere__MerchantSecret: "e2e-secret",
    PayHere__Site: `http://localhost:${process.env.E2E_WEB_PORT ?? "3300"}`,
    PayHere__Pretend: "true",
  },
});
for (const signal of ["SIGINT", "SIGTERM"]) process.on(signal, () => api.kill());
api.on("exit", (code) => process.exit(code ?? 0));
