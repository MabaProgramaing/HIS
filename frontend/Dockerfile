# Builds every module app (each already has its own production baseHref baked into its
# project.json - "/", "/emr/", "/billing/", etc.) and serves them all from one nginx, mirroring
# tools/dev-proxy.mjs's routing exactly so same-origin SSO (cookies + BroadcastChannel) works in
# production the same way it does locally against the proxy.
FROM node:24-alpine AS build
WORKDIR /src
# The base image's npm is pinned by the image tag; its "new major version" notice is noise in the log.
ENV NPM_CONFIG_UPDATE_NOTIFIER=false
COPY package.json package-lock.json ./
# npm's download cache lives in a BuildKit cache mount, so when the lockfile does change only the
# new or bumped packages come off the network. When it does not change, this whole layer is reused.
RUN --mount=type=cache,id=his-npm,target=/root/.npm \
    npm ci --prefer-offline --no-audit --no-fund
COPY . .
# Built one at a time. Nx defaults to three concurrent tasks, and three simultaneous Angular
# production builds exhaust a standard CI runner's memory -- the build gets SIGKILLed part-way with
# no error of its own, which reads as a mysterious "failed to execute bake: signal: killed". Serial
# is slower but finishes; the heap ceiling covers the largest single app.
ENV NODE_OPTIONS=--max-old-space-size=4096 \
    NX_DAEMON=false \
    NX_NO_CLOUD=true
# .nx (the task cache and the database that indexes it) persists between deploys in a cache mount.
# Nx hashes every input of each app, including the staging-domain substitution and the
# dependency versions, so an app whose inputs did not change is restored from the cache
# rather than compiled again. A change to one module rebuilds that module, not all eight.
RUN --mount=type=cache,id=his-nx,target=/src/.nx \
    npx nx run-many --target=build --all --configuration=production --parallel=1

FROM nginx:alpine AS runtime
COPY --from=build /src/dist/his-shell/browser /usr/share/nginx/html
COPY --from=build /src/dist/his-emr/browser /usr/share/nginx/html/emr
COPY --from=build /src/dist/his-billing/browser /usr/share/nginx/html/billing
COPY --from=build /src/dist/his-pharmacy/browser /usr/share/nginx/html/pharmacy
COPY --from=build /src/dist/his-lab/browser /usr/share/nginx/html/lab
COPY --from=build /src/dist/his-inventory/browser /usr/share/nginx/html/inventory
COPY --from=build /src/dist/his-hr/browser /usr/share/nginx/html/hr
COPY --from=build /src/dist/his-workflow/browser /usr/share/nginx/html/workflow
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
