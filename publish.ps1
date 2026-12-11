# Builds the single self-contained TrayDictate.exe into .\publish
dotnet publish "$PSScriptRoot\src\TrayDictate" -c Release -o "$PSScriptRoot\publish"
