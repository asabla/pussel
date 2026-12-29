FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Pussel.csproj Directory.Packages.props Directory.Build.props CodeMetricsConfig.txt .editorconfig .globalconfig ./
RUN dotnet restore
COPY . .
RUN dotnet publish --no-restore -c Release -o /build

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --chown=app:app --from=build /build/ .
RUN mkdir -p /app/cache && chown app:app /app/cache
USER $APP_UID
ENTRYPOINT ["dotnet","Pussel.dll"]
CMD ["serve"]
