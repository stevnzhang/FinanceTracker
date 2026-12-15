# One image: ASP.NET serves the API and the built React app

# 1. Build the frontend
FROM node:26-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# 2. Build the backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src/backend
COPY backend/FinanceTracker.slnx ./
COPY backend/src/FinanceTracker.Api/FinanceTracker.Api.csproj src/FinanceTracker.Api/
RUN dotnet restore src/FinanceTracker.Api/FinanceTracker.Api.csproj
COPY backend/src/ src/
# The OpenAPI document is only needed on developer builds
RUN dotnet publish src/FinanceTracker.Api/FinanceTracker.Api.csproj -c Release -o /app --no-restore \
    -p:OpenApiGenerateDocuments=false

# 3. Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# pg_dump/pg_restore 18 from PostgreSQL's apt repository, since Ubuntu's client is older than the server
RUN apt-get update \
    && apt-get install -y --no-install-recommends postgresql-common \
    && /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y \
    && apt-get install -y --no-install-recommends postgresql-client-18 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=backend /app ./
COPY --from=frontend /src/frontend/dist ./wwwroot/
RUN rm -f wwwroot/README.txt \
    # Command: docker compose exec app reset-password
    && printf '#!/bin/sh\nexec dotnet /app/FinanceTracker.Api.dll reset-password\n' > /usr/local/bin/reset-password \
    && chmod +x /usr/local/bin/reset-password \
    # Command: docker compose exec app restore-backup [file]
    && printf '#!/bin/sh\nexec dotnet /app/FinanceTracker.Api.dll restore-backup "$@"\n' > /usr/local/bin/restore-backup \
    && chmod +x /usr/local/bin/restore-backup \
    # Cookie keys live in a volume so restarts keep you signed in
    && mkdir -p /data/keys && chown -R $APP_UID /data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/data/keys
EXPOSE 8080
ENTRYPOINT ["dotnet", "FinanceTracker.Api.dll"]
