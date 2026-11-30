FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["IntegrationAssistant.MockApi/IntegrationAssistant.MockApi.csproj", "IntegrationAssistant.MockApi/"]
RUN dotnet restore "IntegrationAssistant.MockApi/IntegrationAssistant.MockApi.csproj"
COPY . .
RUN dotnet publish "IntegrationAssistant.MockApi/IntegrationAssistant.MockApi.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "IntegrationAssistant.MockApi.dll"]
