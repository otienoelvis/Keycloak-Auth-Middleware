FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8083

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Packages.props", "."]
COPY ["src/AuthMan.Api/AuthMan.Api.csproj", "src/AuthMan.Api/"]
COPY ["src/AuthMan.Application/AuthMan.Application.csproj", "src/AuthMan.Application/"]
COPY ["src/AuthMan.Domain/AuthMan.Domain.csproj", "src/AuthMan.Domain/"]
COPY ["src/AuthMan.Contract/AuthMan.Contract.csproj", "src/AuthMan.Contract/"]
COPY ["src/AuthMan.Infrastructure/AuthMan.Infrastructure.csproj", "src/AuthMan.Infrastructure/"]
COPY ["src/AuthMan.Events/AuthMan.Events.csproj", "src/AuthMan.Events/"]
RUN dotnet restore "src/AuthMan.Api/AuthMan.Api.csproj"
COPY . .
WORKDIR "/src/src/AuthMan.Api"
RUN dotnet build "./AuthMan.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./AuthMan.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "AuthMan.Api.dll"]
