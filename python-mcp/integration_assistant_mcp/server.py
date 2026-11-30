from typing import Any

from mcp.server.fastmcp import FastMCP

from .client import IntegrationAssistantClient
from .config import load_settings


settings = load_settings()
api = IntegrationAssistantClient(settings)
mcp = FastMCP(
    "integration-assistant",
    instructions="Integration Assistant API icin sirkets ve senkronizasyon islemleri.",
)


@mcp.tool()
async def list_companies() -> Any:
    """Tum aktif sirketleri listeler."""
    return await api.request("GET", "/api/company")


@mcp.tool()
async def create_company(domain: str, score: int = 0) -> Any:
    """Yeni bir sirket kaydi olusturur."""
    return await api.request(
        "POST",
        "/api/company",
        json={"domain": domain, "score": score},
    )


@mcp.tool()
async def update_company(
    company_id: int,
    domain: str | None = None,
    score: int | None = None,
) -> Any:
    """Mevcut sirket kaydinin domain veya skor bilgisini gunceller."""
    payload = {"domain": domain, "score": score}
    payload = {key: value for key, value in payload.items() if value is not None}
    return await api.request("PUT", f"/api/company/{company_id}", json=payload)


@mcp.tool()
async def delete_company(company_id: int) -> Any:
    """Sirket kaydini soft-delete olarak siler."""
    return await api.request("DELETE", f"/api/company/{company_id}")


@mcp.tool()
async def trigger_sync() -> Any:
    """Yeni bir senkronizasyon isini arka planda baslatir."""
    return await api.request("POST", "/api/sync/trigger")


@mcp.tool()
async def retry_failed_record(source_record_id: str) -> Any:
    """Belirli bir kaynak kayit icin manuel yeniden deneme baslatir."""
    return await api.request(
        "POST",
        f"/api/sync/retry/{source_record_id}",
    )


@mcp.tool()
async def list_sync_jobs() -> Any:
    """Tum senkronizasyon islerini listeler."""
    return await api.request("GET", "/api/sync/jobs")


@mcp.tool()
async def list_sync_job_errors(job_id: int) -> Any:
    """Bir senkronizasyon isin basarisiz, gecersiz veya eslesmeyen kayitlarini listeler."""
    return await api.request("GET", f"/api/sync/jobs/{job_id}/errors")


def main() -> None:
    mcp.run(transport="stdio")


if __name__ == "__main__":
    main()


"""
Tool cagirmak için temel şablon:

@mcp.tool()
async def new_tool(parameter: str) -> Any:
     'Tool aciklamasi.'
    return await api.request(
        "POST",
        "/api/endpoint-isim",
        json={"parameter": parameter},
    )
"""