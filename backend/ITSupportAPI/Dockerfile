FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src
COPY ITSupportAPI.csproj .
RUN dotnet restore ITSupportAPI.csproj
COPY . .
RUN dotnet publish ITSupportAPI.csproj -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
RUN apt-get update && apt-get install -y --no-install-recommends curl fontconfig fonts-liberation \
    && rm -rf /var/lib/apt/lists/* \
    && install -d -o app -g app /data/attachments
WORKDIR /app
COPY --from=build /out/ .
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Attachments__StoragePath=/data/attachments
USER app
EXPOSE 8080
HEALTHCHECK --interval=20s --timeout=7s --start-period=20s --retries=3 \
    CMD curl --fail --silent --max-time 6 http://127.0.0.1:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "ITSupportAPI.dll"]
