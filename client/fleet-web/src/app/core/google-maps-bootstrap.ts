import { Loader } from '@googlemaps/js-api-loader';

/** Single load for the whole SPA so libraries stay consistent across routes. */
let mapsReady: Promise<void> | null = null;

/**
 * Loads the Maps JavaScript API once (with `geometry`; safe for all tenant map screens).
 * Reuses the same promise on client-side navigation so follow-up routes still get a working map.
 */
export function ensureGoogleMapsReady(apiKey: string): Promise<void> {
  const key = apiKey.trim();
  if (!key) {
    return Promise.reject(new Error('Google Maps API key is empty'));
  }
  if (mapsReady) {
    return mapsReady;
  }
  const loader = new Loader({
    apiKey: key,
    version: 'weekly',
    libraries: ['geometry'],
  });
  mapsReady = loader
    .load()
    .then(() => undefined)
    .catch((err: unknown) => {
      mapsReady = null;
      throw err;
    });
  return mapsReady;
}

/**
 * Google Maps measures the container when the map is created. After Angular router /
 * Material layout, the size can be wrong until we fire `resize` (tiles stay blank until F5).
 */
export function applyGoogleMapResize(map: google.maps.Map): void {
  const center = map.getCenter();
  const zoom = map.getZoom();
  const fix = () => {
    google.maps.event.trigger(map, 'resize');
    if (center) {
      map.setCenter(center);
    }
    if (zoom != null) {
      map.setZoom(zoom);
    }
  };
  fix();
  requestAnimationFrame(fix);
}
