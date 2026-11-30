# Integration Assistant MCP

Mevcut .NET API'lerini MCP araçlarına bağlayan Python stdio sunucusu.

## Kurulum

```powershell
cd python-mcp
py -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install -e ".[dev]"
Copy-Item .env.example .env
```

API ve Mock API servislerini başlatın. MCP istemcisi OAuth 2.0 client-credentials akışıyla API'den token alır.

## Çalıştırma

```powershell
python -m integration_assistant_mcp.server
```

VS Code MCP yapılandırması için çalışma alanındaki [.vscode/mcp.json](../.vscode/mcp.json) dosyası kullanılır.

## Araçlar

- `list_companies`
- `create_company`
- `update_company`
- `delete_company`
- `trigger_sync`
- `retry_failed_record`
- `list_sync_jobs`
- `list_sync_job_errors`
