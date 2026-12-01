"""Small weather app: a FastAPI backend that asks Open-Meteo (no API key) and serves its own UI."""

import json
import os
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

from fastapi import FastAPI, HTTPException, Query
from fastapi.responses import FileResponse
from fastapi.staticfiles import StaticFiles

GEOCODE_URL = "https://geocoding-api.open-meteo.com/v1/search"
FORECAST_URL = "https://api.open-meteo.com/v1/forecast"
TIMEOUT_SECONDS = 8
STATIC = Path(__file__).parent / "static"

# Set as a PoC variable to change the city the page opens with.
DEFAULT_CITY = os.getenv("DEFAULT_CITY", "Hamburg")

app = FastAPI(title="Weather")


def fetch_json(url: str, params: dict) -> dict:
    """GET url?params and parse the JSON answer. urllib honours HTTP(S)_PROXY from the environment."""
    request = urllib.request.Request(f"{url}?{urllib.parse.urlencode(params)}", headers={"User-Agent": "poc-weather"})
    try:
        with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response:
            return json.load(response)
    except (urllib.error.URLError, TimeoutError) as error:
        raise HTTPException(status_code=502, detail=f"Weather service not reachable: {error}") from error


@app.get("/healthz")
def healthz() -> dict:
    return {"status": "ok"}


@app.get("/api/config")
def config() -> dict:
    return {"defaultCity": DEFAULT_CITY}


@app.get("/api/weather")
def weather(city: str = Query(..., min_length=1, max_length=80)) -> dict:
    places = fetch_json(GEOCODE_URL, {"name": city, "count": 1, "language": "en", "format": "json"}).get("results") or []
    if not places:
        raise HTTPException(status_code=404, detail=f"No place found for '{city}'.")
    place = places[0]
    forecast = fetch_json(FORECAST_URL, {
        "latitude": place["latitude"],
        "longitude": place["longitude"],
        "current": "temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code",
        "daily": "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max",
        "timezone": "auto",
        "forecast_days": 5,
    })
    daily = forecast.get("daily", {})
    return {
        "place": {"name": place.get("name"), "country": place.get("country"), "admin": place.get("admin1")},
        "current": forecast.get("current", {}),
        "days": [
            {
                "date": date,
                "code": daily["weather_code"][i],
                "max": daily["temperature_2m_max"][i],
                "min": daily["temperature_2m_min"][i],
                "rain": daily["precipitation_probability_max"][i],
            }
            for i, date in enumerate(daily.get("time", []))
        ],
    }


@app.get("/")
def index() -> FileResponse:
    return FileResponse(STATIC / "index.html")


app.mount("/static", StaticFiles(directory=STATIC), name="static")
