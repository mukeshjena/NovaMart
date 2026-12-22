# Used for both UIs. DIST is the folder the build writes to.
FROM node:24-alpine AS build
ARG APP
WORKDIR /src
COPY ${APP}/package*.json ./
RUN npm ci                      # copied first so this layer is cached until packages change
COPY ${APP}/ .
RUN npm run build

FROM nginx:alpine
ARG DIST
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/${DIST} /usr/share/nginx/html
