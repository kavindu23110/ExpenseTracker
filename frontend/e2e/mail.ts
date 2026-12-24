import { createServer, type AddressInfo } from "node:net";

/** A mail server on this machine that keeps what it is sent, so tests never email anyone. */
export async function startMailServer() {
  const messages: { to: string; text: string }[] = [];
  const server = createServer((socket) => {
    let to = "";
    let data: string[] | null = null;
    let rest = "";
    socket.on("error", () => {});
    socket.write("220 test\r\n");
    socket.on("data", (chunk) => {
      const lines = (rest + chunk).split("\r\n");
      rest = lines.pop()!;
      for (const line of lines) {
        if (data) {
          if (line !== ".") { data.push(line); continue; }
          messages.push({ to, text: decode(data) });
          data = null;
          socket.write("250 ok\r\n");
        } else if (/^DATA/i.test(line)) {
          data = [];
          socket.write("354 go on\r\n");
        } else if (/^QUIT/i.test(line)) {
          socket.end("221 bye\r\n");
        } else {
          to = line.match(/^RCPT TO:<(.+)>/i)?.[1] ?? to;
          socket.write("250 ok\r\n");
        }
      }
    });
  });
  await new Promise<void>((ready) => server.listen(0, "localhost", ready));
  return { port: (server.address() as AddressInfo).port, messages, close: () => server.close() };
}

/** The body as plain text, undoing the encoding named in the headers. */
function decode(lines: string[]) {
  const split = lines.indexOf("");
  const encoding = lines.slice(0, split).join("\n").match(/^Content-Transfer-Encoding:\s*(\S+)/im)?.[1].toLowerCase();
  const body = lines.slice(split + 1).map((l) => l.replace(/^\.\./, "."));
  if (encoding === "base64") return Buffer.from(body.join(""), "base64").toString("utf8");
  if (encoding !== "quoted-printable") return body.join("\n");
  return body.join("\n").replace(/=\n/g, "").replace(/=([0-9A-F]{2})/g, (_, hex) => String.fromCharCode(parseInt(hex, 16)));
}
