# MULTI-STAGE BUILD: compile with the large SDK image, ship only the small runtime image.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Services/Catalog/NovaMart.Catalog.Api/NovaMart.Catalog.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
# run as a non-root user
USER $APP_UID
ENTRYPOINT ["dotnet", "NovaMart.Catalog.Api.dll"]