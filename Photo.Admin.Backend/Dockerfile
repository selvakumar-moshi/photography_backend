FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files
COPY SSIL.AdminPanel.Backend.sln .
COPY SSIL.AdminPanel.Backend/SSIL.AdminPanel.Backend.csproj SSIL.AdminPanel.Backend/

# Restore dependencies
RUN dotnet restore SSIL.AdminPanel.Backend/SSIL.AdminPanel.Backend.csproj

# Copy everything else and build
COPY SSIL.AdminPanel.Backend/. SSIL.AdminPanel.Backend/
WORKDIR /src/SSIL.AdminPanel.Backend
RUN dotnet publish -c Release -o /app/publish

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SSIL.AdminPanel.Backend.dll"]