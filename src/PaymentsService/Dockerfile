FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/PaymentsService/PaymentsService.csproj src/PaymentsService/
RUN dotnet restore src/PaymentsService/PaymentsService.csproj

COPY . .
WORKDIR /src/src/PaymentsService
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PaymentsService.dll"]