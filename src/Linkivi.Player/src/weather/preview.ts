// What the back-office previews draw as the screen draws it (wwwroot/widgets.js): the weather's icons and reading of the forecast, the
// QR code and the countdown.
import { countdownView, unitsOf } from "../countdown.ts";
import { isQrLink, qrSvg } from "../qr.ts";
import { weatherView } from "./forecast.ts";
import { skyIcon } from "./sky.ts";

const host = window as unknown as Record<string, object>;
host.LinkiviWeather = { skyIcon, weatherView };
host.LinkiviQr = { qrSvg, isQrLink };
host.LinkiviCountdown = { countdownView, unitsOf };
