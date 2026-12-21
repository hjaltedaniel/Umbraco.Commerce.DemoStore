FROM --platform=$BUILDPLATFORM node:24-alpine AS storefront
WORKDIR /shop
COPY src/Umbraco.Commerce.DemoStore.Web/package*.json ./
RUN npm ci
COPY src/Umbraco.Commerce.DemoStore.Web/Client/ Client/
COPY src/Umbraco.Commerce.DemoStore.Web/tsconfig.json src/Umbraco.Commerce.DemoStore.Web/vite.config.ts ./
RUN npm run build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY src/ src/
COPY --from=storefront /shop/wwwroot/islands/ src/Umbraco.Commerce.DemoStore.Web/wwwroot/islands/
RUN dotnet publish src/Umbraco.Commerce.DemoStore.Web -c Release -a "$TARGETARCH" --no-self-contained -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /publish/ ./
COPY --from=build --chown=app:app /src/src/Umbraco.Commerce.DemoStore.Web/wwwroot/media/ ./wwwroot/media/
RUN mkdir -p umbraco/Data umbraco/Logs /home/app/.aspnet/DataProtection-Keys \
    && chown -R app:app umbraco /home/app/.aspnet
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Umbraco.Commerce.DemoStore.Web.dll"]
