# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy csproj files  to leverage Docker layer caching
COPY ["src/PaymentEngine.Api/PaymentEngine.Api.csproj", "src/PaymentEngine.Api/"]
COPY ["src/PaymentEngine.Application/PaymentEngine.Application.csproj", "src/PaymentEngine.Application/"]
COPY ["src/PaymentEngine.Core.Domain/PaymentEngine.Core.Domain.csproj", "src/PaymentEngine.Core.Domain/"]
COPY ["src/PaymentEngine.Infrastructure/PaymentEngine.Infrastructure.csproj", "src/PaymentEngine.Infrastructure/"]

RUN dotnet restore "src/PaymentEngine.Api/PaymentEngine.Api.csproj"

# Copy and publish
COPY src/ src/
WORKDIR "/src/src/PaymentEngine.Api"
RUN dotnet publish "PaymentEngine.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Minimal Runtime Image
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Run as non-root user for container security
USER app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PaymentEngine.Api.dll"]