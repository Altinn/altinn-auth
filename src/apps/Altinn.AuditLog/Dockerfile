# Build from the repository root: docker build -f src/apps/Altinn.AuditLog/Dockerfile .

# Building the auditlog api
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:044eb0d119adb0b9f8a2a9ad039742d61aa70ff17a8e9d67648464250da0193e AS build
ARG SOURCE_REVISION_ID=LOCALBUILD

WORKDIR /build
COPY src/apps/Altinn.AuditLog/Directory.* src/apps/Altinn.AuditLog/.editorconfig ./
COPY src/apps/Altinn.AuditLog/src/ src/
RUN echo "Building Altinn.Auth.AuditLog with SourceRevisionId=${SOURCE_REVISION_ID}"
RUN dotnet publish src/Altinn.Auth.AuditLog/Altinn.Auth.AuditLog.csproj -c Release -o /app_output -p SourceRevisionId=${SOURCE_REVISION_ID}

# Building the final image
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a AS final
EXPOSE 5166
WORKDIR /app
COPY --from=build /app_output .
RUN mkdir /tmp/logtelemetry
ENTRYPOINT ["dotnet", "Altinn.Auth.AuditLog.dll"]
