# Wink dashboard: Node build stage, nginx runtime on port 8801.
# Build from the repository root:  docker build -t jchristn77/wink-dashboard:v0.3.0 dashboard

FROM node:22.21.1-alpine3.22 AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

FROM nginx:1.28.0-alpine AS runtime
RUN apk add --no-cache curl
# The Wink server, as seen from this container. nginx passes the API, live video, and recordings to it.
ENV WINK_SERVER_URL=http://wink-server:8800
# Docker's own name server. Other container engines may need another address.
ENV NGINX_RESOLVER=127.0.0.11
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
# Run everything as the nginx user: it needs a writable pid file, configuration folder, and cache.
RUN rm -f /etc/nginx/conf.d/default.conf \
    && sed -i -e 's|^pid .*|pid /tmp/nginx.pid;|' -e '/^user /d' /etc/nginx/nginx.conf \
    && chown -R nginx:nginx /etc/nginx/conf.d /var/cache/nginx
USER nginx
EXPOSE 8801
HEALTHCHECK --interval=5s --timeout=3s --retries=2 CMD curl -fsS http://127.0.0.1:8801/healthz || exit 1
