# One Dockerfile for every .NET service. MULTI-STAGE: the big SDK image builds, the small runtime image runs.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "$PROJECT" -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG DLL
ENV DLL=$DLL
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
# bash, not sh: sh drops environment variables with a hyphen, such as ReverseProxy__Clusters__catalog-hubs__...
ENTRYPOINT ["bash", "-c", "exec dotnet $DLL"]
