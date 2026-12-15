# WinForms Comfort Tool

A Visual Studio extension that improves the WinForms designer experience by fixing common annoyances and adding quality-of-life features for daily WinForms development.

<p style="color: #d9534f;"><strong>⚠️ Warning:</strong>Compatibility with Visual Studio 2026 is limited as the VS 2026 WinForms Designer is currently unstable.</p>      
<p><strong>For WinForm project using Visual Studio 2022 or earlier is strongly recommended.</strong></p>    

## Current Features

### Restore Last Selected Property

Automatically restores the last selected property for a control or form when returning to the WinForms designer.

Instead of always starting at the default property (usually *Text*), the Property Grid returns to the property you were previously working on.

### Remember Property Grid Name Column Width

Saves and restores the width of the Property Grid name column.

No more resizing it every time Visual Studio is restarted.

### Per-Project Persistence

Settings are stored per project, allowing different WinForms projects to maintain their own Property Grid state and preferences.

### Automatic Designer Tracking

Works while navigating between:

- Forms
- UserControls
- Components
- Different WinForms designers

The extension automatically updates the Property Grid state based on the current designer selection.

## Planned Features

Future ideas include:

- Additional Property Grid quality-of-life improvements
- Designer productivity enhancements
- More WinForms workflow optimizations
- Community-requested features

## Installation

### Visual Studio Marketplace

Install directly from the Visual Studio Marketplace.    
Link here soon

### Build From Source

```bash
git clone https://github.com/yourname/WinFormsComfortTool.git
```

Open the solution in Visual Studio and build the VSIX project.

## Why?

WinForms is still widely used for business, manufacturing, enterprise, and internal applications.

While the framework remains productive, certain parts of the Visual Studio design experience can become repetitive and slow down everyday development.

WinForms Comfort Tool focuses on small improvements that reduce friction while keeping the standard WinForms workflow intact.

## Contributing

Issues, suggestions, feature requests, and pull requests are welcome.

If a WinForms designer annoyance bothers you repeatedly, there is a good chance it could become a feature of this extension.
