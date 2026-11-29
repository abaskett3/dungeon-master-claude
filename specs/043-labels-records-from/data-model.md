# Data model: The label backtest reads the campaigns from an audited copy

No new data. Two folders take part in a run:

| Folder | Given by | Read for | Written |
|---|---|---|---|
| The log folder | `--folder` | its Claude Code project folder's logs; which campaign and file each edit is in | never |
| The campaigns' folder | `--records-from`, else `--folder` | each campaign's records, PCs' sheets and session logs, and those of the campaigns it continues | never |

Both must be DMC folders. The work folder must be outside both and outside both Claude Code project folders.

`summary.txt` gains two lines after its first, before the counts:

```
campaigns read from: <the campaigns' folder, full path>
records: today's, not as they were at each edit (spec 039 research R4)
```
