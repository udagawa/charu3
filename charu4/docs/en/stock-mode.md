# Stock mode

Stock mode lets you "collect copies now and paste them in order later".
It is handy when gathering text from various places in a document and pasting it all somewhere else.

## Usage

1. Press `Ctrl+Muhenkan` (the stock mode key; Muhenkan is the NonConvert key on Japanese keyboards) or turn on **Stock mode** in the tray menu
   (the tray icon changes)
2. Copy the text you want with `Ctrl+C`, one after another — each is stored as a one-time item at the root of the tree
3. At the destination, each press of `Ctrl+V` pastes the collected text one item at a time
4. Stock mode ends automatically once everything is pasted (configurable)

## Settings

These can be changed in [Settings → Stock mode](settings.md#stock-mode).

| Setting | Description |
|---|---|
| Paste order | FIFO (oldest copy first) / LIFO (newest copy first) / Keep order |
| Do not record the same text copied consecutively | Duplicate check |
| Do not clear the clipboard when one-time items run out | Behavior after pasting the last item |
| End stock mode when one-time items run out | |
| Delete one-time items when stock mode ends | |
| Play a sound on copy / paste | Specify a WAVE file |

## About the paste key

While stock mode is on, Charu4 intercepts the paste key (`Ctrl+V` by default).
If an app uses a different paste key, register per-app keys in [Key settings](settings.md#key-settings).
The foreground window is checked at a fixed interval (400ms by default), and key settings switch automatically.
