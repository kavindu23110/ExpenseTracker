// Starts the API for end-to-end tests on its own empty database, so tests never touch real bills.
// The database is dropped first, and the API is built into its own folder so a running dev API's locked files don't matter.
import { execFileSync, spawn } from "node:child_process";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const out = path.join(root, ".e2e", "api");
const db = "ExpenseTracker_E2E";

execFileSync("sqlcmd", ["-S", "localhost", "-E", "-C", "-b", "-Q",
  `IF DB_ID('${db}') IS NOT NULL BEGIN ALTER DATABASE [${db}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [${db}]; END`], { stdio: "inherit" });
execFileSync("dotnet", ["build", path.join(root, "backend", "ExpenseTracker.Api"), "-o", out, "--nologo", "-v", "q"], { stdio: "inherit" });

const api = spawn("dotnet", [path.join(out, "ExpenseTracker.Api.dll")], {
  cwd: out,
  stdio: "inherit",
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: "Development",
    ASPNETCORE_URLS: "http://localhost:5300",
    ConnectionStrings__Default: `Server=localhost;Database=${db};Integrated Security=true;TrustServerCertificate=true`,
  },
});
for (const signal of ["SIGINT", "SIGTERM"]) process.on(signal, () => api.kill());
api.on("exit", (code) => process.exit(code ?? 0));
