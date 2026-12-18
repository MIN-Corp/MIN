FROM mcr.microsoft.com/dotnet/runtime:8.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Cli/MIN.Cli/MIN.Cli.csproj", "Cli/MIN.Cli/"]
RUN dotnet restore "Cli/MIN.Cli/MIN.Cli.csproj"
COPY . .
WORKDIR "/src/Cli/MIN.Cli"
RUN dotnet build "./MIN.Cli.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./MIN.Cli.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "MIN.Cli.dll"]
