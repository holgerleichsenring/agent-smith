# poc-weather

A small weather app to try the PoC platform with. FastAPI serves a single page and two JSON routes and asks [Open-Meteo](https://open-meteo.com) for the forecast, which needs no API key.

It is shaped the way a PoC upload has to be:

- **One port.** The final stage has exactly one `EXPOSE 8080`, and uvicorn listens on it.
- **Non-root.** `USER 10001` is numeric, so the cluster can check `runAsNonRoot` without looking the user up.
- **A plain variable.** `DEFAULT_CITY` sets the city the page opens with (Hamburg if it is unset). Add it on the import page as a plain variable, not a secret one: it is not a secret, and a plain variable is committed in plain text.
- **A readiness path.** `GET /healthz` answers `{"status": "ok"}`. Set it as the PoC's readiness path on its page, or leave the default TCP check on the port.
- **Current packages.** The image runs `apt-get upgrade` so it picks up Debian fixes the base image does not carry yet, which keeps the image scan quieter.

The pod needs outbound HTTPS to `geocoding-api.open-meteo.com` and `api.open-meteo.com`. If the cluster sends egress through a proxy, give the template `HTTPS_PROXY`; urllib reads it from the environment.

## Run it locally

```sh
docker build -t poc-weather .
docker run --rm -p 8080:8080 -e DEFAULT_CITY=Lisbon poc-weather
```

Then open <http://localhost:8080>.

## Upload it as a PoC

Zip the folder's **contents**, not the folder, so the `Dockerfile` sits at the top level of the archive:

```sh
cd samples/poc-weather
zip -r ../poc-weather.zip . -x README.md
```

On **PoCs**, choose **Import ZIP**, drop `poc-weather.zip`, pick the target and give it a title and an address. The walkthrough is in [Set up the PoC platform](../../docs/host-it/pocs-platform.md).
