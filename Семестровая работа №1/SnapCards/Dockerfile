
# Этап 1. Сборка приложения
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Копируем всё решение
COPY . .

# Публикуем основное приложение
RUN dotnet publish MiniHttpServer/MiniHttpServer.csproj \
    -c Release \
    -o /app/publish

# Этап 2. Запуск приложения
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

# Сервер принимает подключения на всех интерфейсах
ENV SERVER_HOST=0.0.0.0
ENV SERVER_PORT=8888

EXPOSE 8888

ENTRYPOINT ["dotnet", "MiniHttpServer.dll"]
