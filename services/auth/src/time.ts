/** The time in seconds since 1970, the unit of every lifetime here. */
export function now(): number {
  return Math.floor(Date.now() / 1000);
}
