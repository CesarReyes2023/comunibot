FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src
COPY global.json ./
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/Comunibot.Api/Comunibot.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.14 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
CMD ["sh", "-c", "exec dotnet Comunibot.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]