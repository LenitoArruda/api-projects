<#
.SYNOPSIS
  Aplica a migration das experiências (30/11/2026) e carrega as experiências do currículo.

.DESCRIPTION
  Executa, nesta ordem, com psql e ON_ERROR_STOP (para no primeiro erro):
    1. scripts/manual/apply-20261130-migrations.sql  (cria as 3 tabelas; idempotente)
    2. scripts/seed/003-professional-experiences.sql (5 experiências; idempotente)
  Os dois são reexecutáveis. Os pré-requisitos são as migrations de 29/11 já aplicadas.

  A connection string vem do parâmetro -ConnectionString ou da variável de ambiente DATABASE_URL.
  Use a conexão DIRETA (porta 5432), não o pooler (6543). Ela nunca é exibida nem gravada.

.EXAMPLE
  $env:DATABASE_URL = "postgresql://usuario:senha@host:5432/postgres"
  .\scripts\manual\apply-experiences.ps1

.EXAMPLE
  .\scripts\manual\apply-experiences.ps1 -SkipMigration   # só o seed (tabelas já criadas)
#>
param(
    [string]$ConnectionString = $env:DATABASE_URL,
    [switch]$SkipMigration
)

$ErrorActionPreference = "Stop"

if (-not $ConnectionString) {
    throw "Informe -ConnectionString ou defina DATABASE_URL (formato: postgresql://usuario:senha@host:5432/banco)."
}

if ($ConnectionString -match ":6543(/|\?|$)") {
    throw "A porta 6543 é o pooler do Supabase. Use a conexão direta (porta 5432) para migrations e seeds."
}

$psql = Get-Command psql -ErrorAction SilentlyContinue
if (-not $psql) {
    throw "psql não encontrado no PATH. Instale o cliente do PostgreSQL (https://www.postgresql.org/download/) ou use o SQL Editor do Supabase colando os dois arquivos, na ordem."
}

$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$migration = Join-Path $root "scripts\manual\apply-20261130-migrations.sql"
$seed = Join-Path $root "scripts\seed\003-professional-experiences.sql"

foreach ($file in @($migration, $seed)) {
    if (-not (Test-Path $file)) { throw "Arquivo não encontrado: $file" }
}

function Invoke-SqlFile([string]$path) {
    Write-Host ">> $(Split-Path $path -Leaf)" -ForegroundColor Cyan
    & psql $ConnectionString -v ON_ERROR_STOP=1 -f $path
    if ($LASTEXITCODE -ne 0) { throw "psql falhou ao executar $(Split-Path $path -Leaf) (código $LASTEXITCODE)." }
}

if ($SkipMigration) {
    Write-Host "Migration ignorada (-SkipMigration)." -ForegroundColor Yellow
} else {
    Invoke-SqlFile $migration
}

Invoke-SqlFile $seed

Write-Host ""
Write-Host "Pronto. Confira acima: 5 experiências com suas contagens e a lista de tecnologias sem skill." -ForegroundColor Green
Write-Host "Reexecutar é seguro (não duplica)."
