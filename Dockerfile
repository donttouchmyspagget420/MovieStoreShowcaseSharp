FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY MovieStoreShowcaseSharp.csproj .
RUN dotnet restore MovieStoreShowcaseSharp.csproj
COPY . .
RUN dotnet publish MovieStoreShowcaseSharp.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MovieStoreShowcaseSharp.dll"]
