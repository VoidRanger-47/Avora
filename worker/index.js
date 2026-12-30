const DOWNLOAD_FILES = new Map([
	[
		"/downloads/1.0.1/AvoraSetup-1.0.1.exe",
		Object.freeze({
			upstream:
				"https://github.com/VoidRanger-47/Avora/releases/download/v1.0.1/AvoraSetup-1.0.1.exe",
			filename: "AvoraSetup-1.0.1.exe",
		}),
	],
]);

const ALLOWED_METHODS = new Set(["GET", "HEAD"]);
const FORWARDED_REQUEST_HEADERS = [
	"Range",
	"If-None-Match",
	"If-Modified-Since",
];
const FORWARDED_RESPONSE_HEADERS = [
	"Content-Length",
	"Content-Range",
	"ETag",
	"Last-Modified",
];

function buildDownloadHeaders(upstreamHeaders, filename, status) {
	const headers = new Headers();

	for (const name of FORWARDED_RESPONSE_HEADERS) {
		const value = upstreamHeaders.get(name);
		if (value !== null) {
			headers.set(name, value);
		}
	}

	if (status !== 304) {
		headers.set("Content-Type", "application/octet-stream");
		headers.set("Content-Disposition", `attachment; filename="${filename}"`);
		headers.set("Accept-Ranges", "bytes");
	}

	headers.set("X-Content-Type-Options", "nosniff");
	headers.set("Cache-Control", "public, max-age=31536000, immutable");
	return headers;
}

async function handleDownload(request, entry) {
	if (!ALLOWED_METHODS.has(request.method)) {
		return new Response(JSON.stringify({ error: "Method not allowed" }), {
			status: 405,
			headers: {
				Allow: "GET, HEAD",
				"Content-Type": "application/json; charset=utf-8",
			},
		});
	}

	const upstreamRequestHeaders = new Headers({
		"User-Agent": "Avora-Download-Proxy/1.0",
	});
	for (const name of FORWARDED_REQUEST_HEADERS) {
		const value = request.headers.get(name);
		if (value !== null) {
			upstreamRequestHeaders.set(name, value);
		}
	}

	const upstream = await fetch(entry.upstream, {
		method: request.method,
		headers: upstreamRequestHeaders,
		redirect: "follow",
	});

	if (upstream.status !== 200 && upstream.status !== 206 && upstream.status !== 304) {
		console.error(
			JSON.stringify({
				message: "download upstream unexpected status",
				status: upstream.status,
				filename: entry.filename,
			}),
		);
		await upstream.body?.cancel();
		return new Response(JSON.stringify({ error: "Download temporarily unavailable" }), {
			status: 502,
			headers: { "Content-Type": "application/json; charset=utf-8" },
		});
	}

	const upstreamContentType = (upstream.headers.get("Content-Type") || "").toLowerCase();
	if (upstream.status !== 304 && upstreamContentType.startsWith("text/html")) {
		console.error(
			JSON.stringify({
				message: "download upstream returned html",
				status: upstream.status,
				contentType: upstreamContentType,
				filename: entry.filename,
			}),
		);
		await upstream.body?.cancel();
		return new Response(JSON.stringify({ error: "Invalid upstream package response" }), {
			status: 502,
			headers: { "Content-Type": "application/json; charset=utf-8" },
		});
	}

	const headers = buildDownloadHeaders(upstream.headers, entry.filename, upstream.status);
	const body = request.method === "HEAD" || upstream.status === 304 ? null : upstream.body;

	return new Response(body, {
		status: upstream.status,
		headers,
	});
}

export default {
	async fetch(request, env) {
		const url = new URL(request.url);

		if (url.pathname.startsWith("/downloads/")) {
			const entry = DOWNLOAD_FILES.get(url.pathname);
			if (!entry) {
				return new Response(JSON.stringify({ error: "Not found" }), {
					status: 404,
					headers: { "Content-Type": "application/json; charset=utf-8" },
				});
			}

			try {
				return await handleDownload(request, entry);
			} catch (error) {
				console.error(
					JSON.stringify({
						message: "download proxy error",
						path: url.pathname,
						error: error instanceof Error ? error.message : String(error),
					}),
				);
				return new Response(JSON.stringify({ error: "Download temporarily unavailable" }), {
					status: 502,
					headers: { "Content-Type": "application/json; charset=utf-8" },
				});
			}
		}

		return env.ASSETS.fetch(request);
	},
};
