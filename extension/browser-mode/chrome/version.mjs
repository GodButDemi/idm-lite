const endpoint = "https://godbutdemi.github.io/idm-lite/version.json";

export function isNewer(version, current) {
  const parts = v => typeof v === "string" && /^\d{1,5}(?:\.\d{1,5}){2,3}$/.test(v)
    ? v.split(".").map(Number) : null;
  const a = parts(version), b = parts(current);
  if (!a || !b) throw Error("Geçersiz sürüm");
  for (let i = 0; i < 4; i++) {
    const diff = (a[i] ?? 0) - (b[i] ?? 0);
    if (diff) return diff > 0;
  }
  return false;
}

export async function checkVersion(api, manual, get = fetch) {
  const {lastVersion} = await api.storage.local.get({lastVersion:null});
  const current = api.runtime.getManifest().version;
  if (!manual && lastVersion && Date.now() - lastVersion.checked < 86400000) {
    return isNewer(lastVersion.version,current) ? lastVersion.version : null;
  }
  // GitHub Pages is public. No tabs, headers, identifiers or update URLs are sent.
  const response = await get(endpoint, {credentials:"omit", cache:"no-store", redirect:"error",
    referrerPolicy:"no-referrer", signal:AbortSignal.timeout(5000)});
  if (!response.ok) throw Error("Sürüm bilgisi alınamadı");
  const {extensionVersion:version} = await response.json();
  const newer = isNewer(version,current);
  await api.storage.local.set({lastVersion:{checked:Date.now(),version}});
  return newer ? version : null;
}
