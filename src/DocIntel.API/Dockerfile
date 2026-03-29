FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/DocIntel.Domain/DocIntel.Domain.csproj src/DocIntel.Domain/
COPY src/DocIntel.Application/DocIntel.Application.csproj src/DocIntel.Application/
COPY src/DocIntel.Infrastructure/DocIntel.Infrastructure.csproj src/DocIntel.Infrastructure/
COPY src/DocIntel.API/DocIntel.API.csproj src/DocIntel.API/
RUN dotnet restore src/DocIntel.API/DocIntel.API.csproj

COPY src/ src/
RUN dotnet publish src/DocIntel.API/DocIntel.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080

COPY --from=build /app/publish .

HEALTHCHECK --interval=10s --timeout=3s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "DocIntel.API.dll"]
