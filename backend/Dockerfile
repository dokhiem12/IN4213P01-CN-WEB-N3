FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY backend/Directory.Build.props ./backend/
COPY backend/StudentLaborManagement.slnx ./backend/
COPY backend/src/StudentLabor.Domain/*.csproj ./backend/src/StudentLabor.Domain/
COPY backend/src/StudentLabor.Domain/packages.lock.json ./backend/src/StudentLabor.Domain/
COPY backend/src/StudentLabor.Application/*.csproj ./backend/src/StudentLabor.Application/
COPY backend/src/StudentLabor.Application/packages.lock.json ./backend/src/StudentLabor.Application/
COPY backend/src/StudentLabor.Infrastructure/*.csproj ./backend/src/StudentLabor.Infrastructure/
COPY backend/src/StudentLabor.Infrastructure/packages.lock.json ./backend/src/StudentLabor.Infrastructure/
COPY backend/src/StudentLabor.WebAPI/*.csproj ./backend/src/StudentLabor.WebAPI/
COPY backend/src/StudentLabor.WebAPI/packages.lock.json ./backend/src/StudentLabor.WebAPI/

RUN dotnet restore ./backend/src/StudentLabor.WebAPI/StudentLabor.WebAPI.csproj --locked-mode

COPY backend/src ./backend/src
RUN dotnet publish ./backend/src/StudentLabor.WebAPI/StudentLabor.WebAPI.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN useradd --create-home --shell /usr/sbin/nologin appuser \
    && mkdir -p /home/appuser/.aspnet/DataProtection-Keys \
    && chown -R appuser:appuser /app /home/appuser/.aspnet

COPY --chown=appuser:appuser --from=build /app/publish .
USER appuser

ENV ASPNETCORE_URLS=http://+:5080
EXPOSE 5080

ENTRYPOINT ["dotnet", "StudentLabor.WebAPI.dll"]
