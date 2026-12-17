param(
    [string]$Server = '(localdb)\MSSQLLocalDB',
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = $Server
$builder['Initial Catalog'] = 'master'
$builder['Integrated Security'] = $true
$builder['Connect Timeout'] = 10
$connection = [System.Data.SqlClient.SqlConnection]::new($builder.ToString())

try {
    $connection.Open()
    $files = @('CreateDatabase.sql')
    if ($Verify) { $files += 'VerifyDatabase.sql' }
    foreach ($name in $files) {
        $path = Join-Path (Join-Path $PSScriptRoot 'Database') $name
        $scriptText = [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
        foreach ($batch in [regex]::Split($scriptText, '(?im)^\s*GO[ \t]*$')) {
            if ([string]::IsNullOrWhiteSpace($batch)) { continue }
            $command = $connection.CreateCommand()
            try {
                $command.CommandText = $batch
                $command.CommandTimeout = 60
                $reader = $command.ExecuteReader()
                try {
                    do {
                        while ($reader.Read()) {
                            $values = for ($i = 0; $i -lt $reader.FieldCount; $i++) { $reader.GetValue($i) }
                            Write-Host ($values -join ' | ')
                        }
                    } while ($reader.NextResult())
                } finally { $reader.Dispose() }
            } finally { $command.Dispose() }
        }
        Write-Host "$name OK"
    }
} finally {
    $connection.Dispose()
}
