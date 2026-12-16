FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["TravelBook.Api/TravelBook.Api.csproj", "TravelBook.Api/"]
RUN dotnet restore "TravelBook.Api/TravelBook.Api.csproj"

COPY TravelBook.Api/ TravelBook.Api/
WORKDIR /src/TravelBook.Api
RUN dotnet publish "TravelBook.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "TravelBook.Api.dll"]
