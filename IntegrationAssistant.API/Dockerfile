FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["IntegrationAssistant.API/IntegrationAssistant.API.csproj", "IntegrationAssistant.API/"]
COPY ["IntegrationAssistant.Application/IntegrationAssistant.Application.csproj", "IntegrationAssistant.Application/"]
COPY ["IntegrationAssistant.Domain/IntegrationAssistant.Domain.csproj", "IntegrationAssistant.Domain/"]
COPY ["IntegrationAssistant.Infrastructure/IntegrationAssistant.Infrastructure.csproj", "IntegrationAssistant.Infrastructure/"]
RUN dotnet restore "IntegrationAssistant.API/IntegrationAssistant.API.csproj"

COPY . .
RUN dotnet publish "IntegrationAssistant.API/IntegrationAssistant.API.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "IntegrationAssistant.API.dll"]
