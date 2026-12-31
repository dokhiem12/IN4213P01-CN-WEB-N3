FROM node:22-alpine AS deps
WORKDIR /app
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci

FROM node:22-alpine AS build
WORKDIR /app
ARG NEXT_PUBLIC_API_BASE_URL=http://localhost:5080
ENV NEXT_PUBLIC_API_BASE_URL=${NEXT_PUBLIC_API_BASE_URL}
COPY --from=deps /app/node_modules ./node_modules
COPY frontend/ ./
RUN npm run build

FROM node:22-alpine AS runtime
WORKDIR /app
ENV NODE_ENV=production
ENV PORT=3000
ENV HOSTNAME=0.0.0.0

RUN addgroup -S appgroup && adduser -S appuser -G appgroup \
    && chown appuser:appgroup /app

COPY --chown=appuser:appgroup --from=build /app/package.json ./package.json
COPY --chown=appuser:appgroup --from=build /app/package-lock.json ./package-lock.json
COPY --chown=appuser:appgroup --from=build /app/next.config.ts ./next.config.ts
COPY --chown=appuser:appgroup --from=build /app/public ./public
COPY --chown=appuser:appgroup --from=build /app/.next ./.next
COPY --chown=appuser:appgroup --from=build /app/node_modules ./node_modules

USER appuser
EXPOSE 3000

CMD ["npm", "run", "start"]
