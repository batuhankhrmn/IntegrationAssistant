from datetime import datetime, timedelta, timezone
from typing import Any

import httpx

from .config import Settings


class IntegrationAssistantClient:
    def __init__(self, settings: Settings) -> None:
        self.settings = settings
        self._access_token: str | None = None
        self._expires_at = datetime.min.replace(tzinfo=timezone.utc)

    async def _get_token(self, client: httpx.AsyncClient) -> str:
        now = datetime.now(timezone.utc)
        if self._access_token and now < self._expires_at:
            return self._access_token

        response = await client.post(
            "/connect/token",
            data={
                "grant_type": "client_credentials",
                "client_id": self.settings.client_id,
                "client_secret": self.settings.client_secret,
            },
            headers={"Accept": "application/json"},
        )
        response.raise_for_status()
        payload = response.json()

        self._access_token = payload["access_token"]
        expires_in = int(payload.get("expires_in", 3600))
        self._expires_at = now + timedelta(seconds=max(0, expires_in - 30))
        return self._access_token

    async def request(
        self,
        method: str,
        path: str,
        *,
        json: dict[str, Any] | None = None,
    ) -> Any:
        async with httpx.AsyncClient(
            base_url=self.settings.api_base_url,
            verify=self.settings.verify_tls,
            timeout=30.0,
        ) as client:
            token = await self._get_token(client)
            response = await client.request(
                method,
                path,
                json=json,
                headers={
                    "Authorization": f"Bearer {token}",
                    "Accept": "application/json",
                },
            )
            response.raise_for_status()

            if response.status_code == 204:
                return None
            if "application/json" in response.headers.get("content-type", ""):
                return response.json()
            return {"status_code": response.status_code, "body": response.text}
