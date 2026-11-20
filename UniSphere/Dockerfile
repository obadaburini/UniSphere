# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY UniSphere.csproj ./
RUN dotnet restore UniSphere.csproj

COPY . .
RUN --mount=type=secret,id=sixlabors_license_key,required=true \
    SIXLABORS_LICENSE_KEY="$(cat /run/secrets/sixlabors_license_key)" \
    dotnet publish UniSphere.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /out/ ./
RUN mkdir -p wwwroot/uploads/campus && chown app:app wwwroot/uploads/campus

USER app
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000
ENTRYPOINT ["/bin/sh", "-c", "export ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000}; exec dotnet UniSphere.dll"]
