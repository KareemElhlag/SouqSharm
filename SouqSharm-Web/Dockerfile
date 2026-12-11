# One build of the whole workspace, two small runtime images (onboarding, gateway). Context: SouqSharm-Web (this folder).
FROM node:22-alpine AS build
RUN npm install --global pnpm@12.29.0
WORKDIR /w
COPY . .
RUN --mount=type=cache,target=/pnpm-store pnpm install --frozen-lockfile --store-dir=/pnpm-store
# Same-origin API path, compiled into the bundles. A production build refuses a missing or localhost value.
ENV VITE_API_BASE=/api NEXT_PUBLIC_API_BASE=/api
RUN pnpm build

FROM node:22-alpine AS onboarding
RUN npm install --global pnpm@12.29.0
ENV NODE_ENV=production NEXT_TELEMETRY_DISABLED=1 NEXT_PUBLIC_API_BASE=/api
WORKDIR /w
COPY --from=build /w /w
USER node
EXPOSE 3000
WORKDIR /w/apps/onboarding
CMD ["pnpm", "exec", "next", "start", "--port", "3000", "--hostname", "0.0.0.0"]

FROM caddy:2.10-alpine AS gateway
COPY --from=build /w/apps/admin/dist /srv/admin
COPY --from=build /w/apps/vendor/dist /srv/vendor
COPY dev/compose/Caddyfile /etc/caddy/Caddyfile
