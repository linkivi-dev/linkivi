// The weather of the back-office preview (wwwroot/widgets.js): the same icons and the same reading of the forecast as the screen.
import { weatherView } from "./forecast.ts";
import { skyIcon } from "./sky.ts";

(window as unknown as { LinkiviWeather: object }).LinkiviWeather = { skyIcon, weatherView };
