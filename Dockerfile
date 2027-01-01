FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/ChargeDisputeDesk/ChargeDisputeDesk.csproj src/ChargeDisputeDesk/
RUN dotnet restore src/ChargeDisputeDesk/ChargeDisputeDesk.csproj
COPY src/ src/
RUN dotnet publish src/ChargeDisputeDesk/ChargeDisputeDesk.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "ChargeDisputeDesk.dll"]
