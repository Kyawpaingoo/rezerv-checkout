// frontendReturnUrl for 2C2P (the backend adds ?invoiceNo=). 2C2P's docs don't say whether the browser
// comes back with a GET or a form POST, and a page can't take a POST, so both land here and are sent
// on to the result page. Anything else 2C2P sends is ignored: the result page reads the status from our API.
const resultPath = "/payment/result";

function redirectToResult(request: Request): Response {
  const invoiceNo = new URL(request.url).searchParams.get("invoiceNo");
  const location = invoiceNo ? `${resultPath}?invoiceNo=${encodeURIComponent(invoiceNo)}` : resultPath;

  // 303 makes the browser follow with a GET even after a POST. A relative Location avoids
  // pointing at the container's internal host name when running in Docker.
  return new Response(null, { status: 303, headers: { Location: location } });
}

export function GET(request: Request) {
  return redirectToResult(request);
}

export function POST(request: Request) {
  return redirectToResult(request);
}
