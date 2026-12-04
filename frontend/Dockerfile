FROM node:24-bookworm-slim AS build
WORKDIR /src
COPY package.json package-lock.json ./
COPY frontend/package.json frontend/package-lock.json ./frontend/
RUN npm ci && npm ci --prefix frontend
COPY frontend/index.html frontend/vite.config.js ./frontend/
COPY frontend/public/ ./frontend/public/
COPY frontend/src/ ./frontend/src/
ENV VITE_API_BASE_URL=/api
RUN npm run build --prefix frontend

FROM nginx/nginx-unprivileged:stable-alpine
COPY --from=build /src/frontend/dist/ /usr/share/nginx/html/
COPY deploy/nginx/nginx.conf /etc/nginx/nginx.conf
COPY deploy/nginx/routes.conf /etc/nginx/routes.conf
COPY deploy/nginx/demo.conf /etc/nginx/conf.d/default.conf
COPY deploy/nginx/production.conf /etc/nginx/production.conf
EXPOSE 8080 8443
