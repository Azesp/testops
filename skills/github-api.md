---
name: github-api
description: GitHub REST API interactions for comments, PRs, and pipelines using curl
inclusion: manual
---

# GitHub REST API with curl

Use GitHub REST API for PR comments, actions, and pipeline interactions.

## Prerequisites

- GitHub Personal Access Token (PAT) with `repo` scope
- Repository owner/repo name
- PR number

## Set Environment Variables

```powershell
$env:GITHUB_TOKEN = "ghp_xxxxxxxxxxxxxxxxxxxxxxxx"
$env:REPO = "Azesp/testops"
```

## Get PR Details

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13" `
  | ConvertFrom-Json
```

## Get PR Comments

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json
```

## Get Latest PR Comment

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments?per_page=1" `
  | ConvertFrom-Json
```

## Get PR Review Comments

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13/comments" `
  | ConvertFrom-Json
```

## Get PR Files

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13/files" `
  | ConvertFrom-Json
```

## Get Workflow Runs

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/actions/runs?per_page=5" `
  | ConvertFrom-Json
```

## Get Specific Run Details

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/actions/runs/1234567890" `
  | ConvertFrom-Json
```

## Get Run Artifacts

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/actions/runs/1234567890/artifacts" `
  | ConvertFrom-Json
```

## Download Artifact

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  -o artifact.zip `
  "https://api.github.com/repos/$env:REPO/actions/artifacts/1234567890/zip"
```

## Get Job Logs

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/actions/jobs/1234567890/logs" `
  | Write-Output
```

## Create PR Comment

```powershell
$body = @{
    body = "## Test results`n`n- Total: 10`n- Passed: 10"
} | ConvertTo-Json

curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  -H "Content-Type: application/json" `
  -d $body `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json
```

## Update PR Comment

```powershell
# Get comment ID first
$comments = curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json

# Update specific comment
$body = @{
    body = "Updated comment content"
} | ConvertTo-Json

curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  -H "Content-Type: application/json" `
  -X PATCH `
  -d $body `
  "https://api.github.com/repos/$env:REPO/issues/comments/7675627755"
```

## Get PR Status Checks

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13/check-runs" `
  | ConvertFrom-Json
```

## Get PR Review Status

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13/reviews" `
  | ConvertFrom-Json
```

## Get Latest Commit SHA

```powershell
curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/pulls/13" `
  | ConvertFrom-Json | Select-Object -ExpandProperty head | Select-Object -ExpandProperty sha
```

## Common Patterns

### Parse Comment Body

```powershell
$comments = curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json

$latest = $comments | Sort-Object created_at -Descending | Select-Object -First 1
$latest.body
```

### Filter by Author

```powershell
$comments = curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json

$authorComments = $comments | Where-Object { $_.user.login -eq "azasp" }
```

### Extract Quality Gate Status

```powershell
$body = curl -s -H "Authorization: Bearer $env:GITHUB_TOKEN" `
  "https://api.github.com/repos/$env:REPO/issues/13/comments" `
  | ConvertFrom-Json | Select-Object -First 1 -ExpandProperty body

if ($body -match "Quality gate:.*PASS") {
    Write-Output "All checks passed"
}
```
