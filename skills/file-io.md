---
name: file-io
description: Read and write files using PowerShell commands instead of gh CLI
inclusion: manual
---

# File I/O with PowerShell

Use PowerShell for file operations instead of gh CLI. This provides faster, local operations.

## Read a file

```powershell
Get-Content path\to\file.txt
```

For JSON files, parse with ConvertFrom-Json:

```powershell
Get-Content path\to\file.json | ConvertFrom-Json
```

## Write to a file

```powershell
"content" | Set-Content path\to\file.txt
```

For JSON, use ConvertTo-Json:

```powershell
$data | ConvertTo-Json | Set-Content path\to\file.json
```

## Append to a file

```powershell
"content" | Add-Content path\to\file.txt
```

## List files in a directory

```powershell
Get-ChildItem path\to\directory
```

## Check if a file exists

```powershell
Test-Path path\to\file.txt
```

## Delete a file

```powershell
Remove-Item path\to\file.txt
```

## Copy a file

```powershell
Copy-Item source\path\file.txt destination\path\
```

## Move/Rename a file

```powershell
Move-Item old\path\file.txt new\path\file.txt
```

## Search in files

```powershell
Select-String -Path "*.cs" -Pattern "search term"
```
