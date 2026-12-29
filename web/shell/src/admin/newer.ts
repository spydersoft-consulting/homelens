/** The newest later version, skipping pre-releases unless one is installed. */
export const newer = (versions: string[], installed: string) => {
  const at = versions.indexOf(installed.split("+")[0].toLowerCase());
  if (at < 0) return undefined;
  return versions
    .slice(at + 1)
    .reverse()
    .find((version) => installed.includes("-") || !version.includes("-"));
};
