# Keep the source archive rebuildable without shipping drafts or gallery files.
function Get-SeaDeskArtwork {
    $art = Join-Path (Split-Path -Parent $PSScriptRoot) 'art\sea-desk'
    foreach ($name in '01-typing.png','01b-keypress.png','02-lift.png','02b-wrist.png','03-turn.png','04-grip.png','plate.png') {
        Get-Item -LiteralPath (Join-Path $art $name) -ErrorAction Stop
    }
}

# All executable targets use the same compact whale sprites.
function Get-SeaWhaleResourceArgs {
    '/resource:package\Workshop.tpl,Workshop.tpl'
    '/resource:package\stage\bao.png,bao.png'
    '/resource:package\stage\bao-walk.zip,bao-walk.zip'
    '/resource:package\stage\bob-views.jpg,bob-views.jpg'
    '/resource:art\BobRoam.png,bob-roam.png'
    '/resource:package\stage\sea-turn.dat,sea-turn.dat'
    '/resource:package\stage\whale.png,whale.png'
    '/resource:package\stage\desk-atlas.png,desk-atlas.png'
    '/resource:art\sea-desk\plate.png,plate.png'
}
