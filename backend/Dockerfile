FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY Api/Api.csproj                 Api/
COPY Application/Application.csproj Application/
COPY Domain/Domain.csproj           Domain/
COPY Infra/Infra.csproj             Infra/
RUN dotnet restore Api/Api.csproj

COPY Api/         Api/
COPY Application/ Application/
COPY Domain/      Domain/
COPY Infra/       Infra/
RUN dotnet publish Api/Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

USER $APP_UID

ENTRYPOINT ["dotnet", "Api.dll"]
