# Stock mode

Stock mode lets you "collect copies now and paste them in order later".
It is handy when gathering text from various places in a document and pasting it all somewhere else.

## Usage

1. Turn on **Stock mode** in the tray menu. If you set a stock mode key, you can also toggle it with that key (none by default; "Stock mode toggle" in [Settings → Popup](settings.md#popup))
   (the tray icon changes)
2. Copy the text you want with `Ctrl+C`, one after another — each is stored as a one-time item at the root of the tree
3. At the destination, each press of `Ctrl+V` pastes the collected text one item at a time
4. Items are pasted oldest copy first, and stock mode ends automatically once everything is pasted

Copied images are not recorded while stock mode is on.

## Settings

These can be changed in [Settings → Stock mode](settings.md#stock-mode).

| Setting | Description |
|---|---|
| Do not record the same text copied consecutively | Duplicate check |

The rest of the behavior is fixed:

- Paste order is always FIFO (oldest copy first)
- When the stock is empty, the clipboard is left as it is (its current contents are pasted and stock mode ends)
- Stock mode ends automatically when all stock items have been pasted. It also ends when the popup is closed while there are no one-time items
- One-time items are kept when you turn stock mode off

## About the paste key

While stock mode is on, Charu4 intercepts the paste key (`Ctrl+V` by default).
It cannot tell a paste key sent by another app from one you press. With apps that paste by sending `Ctrl+V`, such as PowerToys Advanced Paste,
the collected text is pasted instead of that app's content. Turn stock mode off before using them.
If an app uses a different paste key, register per-app keys in [Key settings](settings.md#key-settings).
Stock mode paste always sends the paste key regardless of the send method setting, and uses only the first matching per-app setting.
The foreground window is checked at a fixed interval (400ms by default), and key settings switch automatically.
