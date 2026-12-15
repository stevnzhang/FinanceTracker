# Replaces everything in the test database with a copy of the app's database
# Run from anywhere: .\scripts\copy-to-test-db.ps1
Set-Location (Join-Path $PSScriptRoot '..')

docker compose --profile test up -d --wait testdb
if ($LASTEXITCODE -ne 0) { throw 'The test database did not start' }

# Runs inside the test database container: dump the app's database over Docker's network, then restore it into a fresh test database
# Joined into one line because this file's Windows line endings would break a Linux shell
$copy = @(
    'set -eo pipefail'
    'export PGPASSWORD="$POSTGRES_PASSWORD"'
    'dropdb --if-exists --force -U financetracker financetracker'
    'createdb -U financetracker financetracker'
    'pg_dump -h db -U financetracker -d financetracker --format=custom | pg_restore -U financetracker -d financetracker --no-owner --exit-on-error'
) -join '; '
docker compose --profile test exec -T testdb bash -c $copy
if ($LASTEXITCODE -ne 0) { throw 'The copy failed; the test database may be empty, run this again' }

Write-Host 'The test database now holds a copy of the app database'
