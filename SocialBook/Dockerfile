FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app

COPY ["SocialBook/SocialBook.csproj", "SocialBook/"]
RUN dotnet restore "SocialBook/SocialBook.csproj"

COPY . .

WORKDIR "/app/SocialBook"
RUN dotnet publish "SocialBook.csproj" -c Release -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .

EXPOSE 8080
ENTRYPOINT ["dotnet", "SocialBook.dll"]
