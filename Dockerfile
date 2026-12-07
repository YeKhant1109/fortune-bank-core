FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Bank.Shared/Bank.Shared.csproj src/Bank.Shared/
COPY src/Bank.Api/Bank.Api.csproj src/Bank.Api/
RUN dotnet restore src/Bank.Api/Bank.Api.csproj

COPY src/Bank.Shared/ src/Bank.Shared/
COPY src/Bank.Api/ src/Bank.Api/
RUN dotnet publish src/Bank.Api/Bank.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "Bank.Api.dll"]