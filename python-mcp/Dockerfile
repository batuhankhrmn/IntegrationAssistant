FROM python:3.12-slim
WORKDIR /app
COPY pyproject.toml ./
COPY integration_assistant_mcp ./integration_assistant_mcp
RUN pip install --no-cache-dir .
ENV INTEGRATION_API_BASE_URL=http://api:8080
ENV INTEGRATION_API_VERIFY_TLS=false
ENTRYPOINT ["integration-assistant-mcp"]
