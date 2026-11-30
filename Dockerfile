# Build da API (.NET 8) para hospedagem em container (Vercel Container Runtime ou Cloud Run).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ApiProjetos/ApiProjetos.csproj ApiProjetos/
RUN dotnet restore ApiProjetos/ApiProjetos.csproj
COPY ApiProjetos/ ApiProjetos/
RUN dotnet publish ApiProjetos/ApiProjetos.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_ENVIRONMENT=Production DOTNET_EnableDiagnostics=0
# A Vercel informa a porta em PORT; o Kestrel escuta em 0.0.0.0 nessa porta (padrão 8080).
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet ApiProjetos.dll"]
