FROM aspnet-builder AS build
RUN dotnet publish /src/apps/RepoCtl.Daemon/src/RepoCtl.Daemon -f net10.0 -c Release -o /app

FROM aspnet-runtime AS final
COPY --from=build /app .
ENTRYPOINT ["dotnet", "RepoCtl.Daemon.dll"]
