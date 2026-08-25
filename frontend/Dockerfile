# Estágio 1: build - compila a aplicação Angular
FROM node:22-bookworm AS build

WORKDIR /app

COPY frontend/korp-frontend/package*.json ./
RUN npm install

COPY frontend/korp-frontend/ ./
RUN npm run build

# Estágio 2: imagem final - Nginx servindo os arquivos estáticos gerados
FROM nginx:alpine

COPY --from=build /app/dist/korp-frontend/browser /usr/share/nginx/html

EXPOSE 80