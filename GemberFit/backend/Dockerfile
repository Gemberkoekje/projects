# Runtime only: CI publishes the API into publish/ and this image just carries the output. No SDK,
# no ARG, no secret baked in; every setting arrives as an environment variable.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

WORKDIR /app
COPY publish/ .

# The aspnet image ships a non-root account as $APP_UID. Nothing here touches the filesystem: all
# data lives in PostgreSQL.
USER $APP_UID

ENTRYPOINT ["dotnet", "GemberFit.Api.dll"]
