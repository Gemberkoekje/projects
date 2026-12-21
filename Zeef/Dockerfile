# Runtime only: CI publishes the app into publish/ and this image just carries the output. No SDK,
# no ARG, no secret baked in; every setting arrives as an environment variable.
#
# DESIGN.md 6.2 plans one deviation: ffprobe, for the import verifier. That comes with the verifier;
# the software path needs nothing beyond the runtime.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

WORKDIR /app
COPY publish/ .

# The aspnet image's non-root account. On the cluster the pod runs as 1000:100 instead (the Servarr
# stack's PUID/PGID), so what Zeef writes under /data belongs to the same owner as the rest.
USER $APP_UID

ENTRYPOINT ["dotnet", "Zeef.WebApp.dll"]
