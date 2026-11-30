import os
from dataclasses import dataclass

from dotenv import load_dotenv


@dataclass(frozen=True)
class Settings:
    api_base_url: str
    client_id: str
    client_secret: str
    verify_tls: bool


def load_settings() -> Settings:
    load_dotenv()

    api_base_url = os.getenv("INTEGRATION_API_BASE_URL", "http://localhost:8080").rstrip("/")
    client_id = os.getenv("INTEGRATION_API_CLIENT_ID", "integration-assistant-swagger")
    client_secret = os.getenv("INTEGRATION_API_CLIENT_SECRET", "")

    if not client_secret:
        raise RuntimeError(
            "INTEGRATION_API_CLIENT_SECRET ayarlanmalidir."
        )

    verify_tls = os.getenv("INTEGRATION_API_VERIFY_TLS", "true").lower() not in {
        "0",
        "false",
        "no",
        "off",
    }

    return Settings(
        api_base_url=api_base_url,
        client_id=client_id,
        client_secret=client_secret,
        verify_tls=verify_tls,
    )
