# Multi-stage build for .NET 10 Blazor Server app
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Layer 1: restore (cached unless .csproj files change)
COPY MassTestTool.slnx ./
COPY src/MassTestTool/MassTestTool.csproj src/MassTestTool/
# Restore only the web project (tests stay out of the image)
RUN dotnet restore src/MassTestTool/MassTestTool.csproj

# Layer 2: copy full source and publish
COPY src/ src/
RUN dotnet publish src/MassTestTool/MassTestTool.csproj \
    -c Release -o /app

# Runtime image — ASP.NET Core runtime, no SDK
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MassTestTool.dll"]
