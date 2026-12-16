# Build from the repository root: docker build -f src/apps/Altinn.AMUI/Dockerfile .

# Building accessmanagement frontend
FROM node:22-slim@sha256:be979e5523c76fa4d5ca4ebd3099078f220aa47ec39c48ad5b5df9314debd6eb AS generate-accessmanagement-frontend

WORKDIR /build
COPY src/apps/Altinn.AMUI/frontend/ .
RUN corepack enable && \
    yarn --immutable && \
    yarn build

# Building the backend
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:044eb0d119adb0b9f8a2a9ad039742d61aa70ff17a8e9d67648464250da0193e AS generate-accessmanagement-backend

WORKDIR /build
COPY src/apps/Altinn.AMUI/Directory.* src/apps/Altinn.AMUI/stylecop.json src/apps/Altinn.AMUI/.editorconfig ./
COPY src/apps/Altinn.AMUI/src/ src/
RUN dotnet publish src/Altinn.AMUI/Altinn.AMUI.csproj -c Release -o /app_output

# Building the final image
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a AS final

WORKDIR /app
EXPOSE 80

# Installing package for time zone functionality
RUN apk add --no-cache tzdata

ENV ASPNETCORE_ENVIRONMENT=Development
ENV ASPNETCORE_HTTP_PORTS=80

COPY --from=generate-accessmanagement-backend /app_output .
COPY --from=generate-accessmanagement-frontend /build/dist/assets ./wwwroot/accessmanagement/assets
COPY --from=generate-accessmanagement-frontend /build/src/localizations ./wwwroot/accessmanagement/localizations
COPY --from=generate-accessmanagement-frontend /build/dist/.vite/manifest.json ./wwwroot/accessmanagement

RUN mkdir /tmp/logtelemetry

ENTRYPOINT ["dotnet", "Altinn.AMUI.dll"]