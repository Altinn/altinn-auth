# Build from the repository root: docker build -f src/apps/Altinn.AuditLog/Dockerfile .

# Building the auditlog api
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:7d98d5883675c6bca25b1db91f393b24b85125b5b00b405e55404fd6b8d2aead AS build
ARG SOURCE_REVISION_ID=LOCALBUILD

WORKDIR /build
COPY src/apps/Altinn.AuditLog/Directory.* src/apps/Altinn.AuditLog/.editorconfig ./
COPY src/apps/Altinn.AuditLog/src/ src/
RUN echo "Building Altinn.Auth.AuditLog with SourceRevisionId=${SOURCE_REVISION_ID}"
RUN dotnet publish src/Altinn.Auth.AuditLog/Altinn.Auth.AuditLog.csproj -c Release -o /app_output -p SourceRevisionId=${SOURCE_REVISION_ID}

# Building the final image
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:27b6b84beeede74fd16886177d360799c8e4299ceadfbd64eef57bafead7878a AS final
EXPOSE 5166
WORKDIR /app
COPY --from=build /app_output .
RUN mkdir /tmp/logtelemetry
ENTRYPOINT ["dotnet", "Altinn.Auth.AuditLog.dll"]
