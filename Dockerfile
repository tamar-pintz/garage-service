# שלב 1: בניית אתר React. התוצר נכתב ל-/src/server/wwwroot
FROM node:22-slim AS client
WORKDIR /src/client
COPY client/package.json client/package-lock.json ./
RUN npm ci
COPY client/ ./
RUN npm run build

# שלב 2: בניית השרת, יחד עם האתר
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS server
WORKDIR /src/server
COPY server/GarageService.csproj ./
RUN dotnet restore
COPY server/ ./
COPY --from=client /src/server/wwwroot ./wwwroot
RUN dotnet publish -c Release -o /out

# שלב 3: רק מה שנחוץ להרצה, בלי קוד מקור וכלי פיתוח
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app/server
COPY --from=server /out ./
COPY seed/ /app/seed/

# המסד נוצר מנתוני הדוגמה בכל הפעלה, עם הסיסמאות שהוגדרו ב-Render. garage.db לא נכנס לתמונה
ENV DatabasePath=/tmp/garage.db
ENV BehindProxy=true

# משתמש מוגבל שמגיע עם התמונה, ולא root
USER $APP_UID

# Render קובע את הפורט במשתנה PORT
CMD ["sh", "-c", "exec dotnet GarageService.dll --urls http://0.0.0.0:${PORT:-10000}"]
