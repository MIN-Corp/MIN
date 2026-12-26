FROM mcr.microsoft.com/dotnet/runtime:8.0 AS base
ENV HOME=/home/app \
    DOTNET_EnableDiagnostics=0
WORKDIR /app
RUN mkdir -p /home/app/.local/share/MIN && chown -R $APP_UID /home/app
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY . .
RUN dotnet publish "Cli/MIN.Cli/MIN.Cli.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
STOPSIGNAL SIGINT
ENTRYPOINT ["dotnet", "MIN.Cli.dll"]
