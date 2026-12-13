export const API = "/api/v1";

/** A JSON request. Throws with the server's message when it refuses. */
export async function send(method: string, path: string, body?: unknown) {
  const response = await fetch(API + path, {
    method,
    headers: body === undefined ? undefined : { "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { error?: string } | null;
    throw new Error(problem?.error ?? `${response.status} ${response.statusText}`);
  }
  return response;
}
