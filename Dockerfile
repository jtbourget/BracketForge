FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["BracketForge.Web/BracketForge.Web.csproj", "BracketForge.Web/"]
RUN dotnet restore "BracketForge.Web/BracketForge.Web.csproj"

COPY . .
RUN dotnet publish "BracketForge.Web/BracketForge.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BracketForge.Web.dll"]
