#!/usr/bin/env python3
# YA-GT - descrizioni per i gestori di pacchetti di Windows 10/11 (winget, Scoop, Chocolatey), generate a ogni Release.
# Uso: genera.py <versione> <cartella con i file .sha256 della Release> <cartella di uscita>
# L'invio ai registri (microsoft/winget-pkgs, bucket Scoop, community.chocolatey.org) NON e' automatico: lo decide IC8TEM.
import json, os, sys
ver, dist, out = sys.argv[1], sys.argv[2], sys.argv[3]
R = 'https://github.com/ic8tem/ya-gt/releases/download/v%s/' % ver
def sha(n):
    return open(os.path.join(dist, n + '.sha256')).read().split()[0].upper()
setup = 'YA-GT-%s-windows-x64-setup.exe' % ver
zipw = 'YA-GT-%s-windows-x64-portatile.zip' % ver
desc = ('Layered map of who hears you and who you hear (PSKReporter, RBN, DX clusters), greyline, KC2G MUF, NOAA aurora, '
        'LoTW grids, QLog and UDP decodes, with a VOACAP propagation tab. By Costantino Cerrotta IC8TEM.')
# --- winget (manifest 1.6, tre file); YA-GT per Windows 7 resta fuori: winget non esiste su Windows 7
w = os.path.join(out, 'winget', 'manifests', 'i', 'ic8tem', 'YA-GT', ver); os.makedirs(w, exist_ok=True)
open(os.path.join(w, 'ic8tem.YA-GT.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-GT\nPackageVersion: %s\nDefaultLocale: en-US\nManifestType: version\nManifestVersion: 1.6.0\n' % ver)
open(os.path.join(w, 'ic8tem.YA-GT.installer.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-GT\nPackageVersion: %s\nInstallerType: inno\nScope: user\nInstallModes:\n  - interactive\n  - silent\n'
    'UpgradeBehavior: install\nMinimumOSVersion: 10.0.0.0\nInstallers:\n  - Architecture: x64\n    InstallerUrl: %s%s\n    InstallerSha256: %s\n'
    'ManifestType: installer\nManifestVersion: 1.6.0\n' % (ver, R, setup, sha(setup)))
open(os.path.join(w, 'ic8tem.YA-GT.locale.en-US.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-GT\nPackageVersion: %s\nPackageLocale: en-US\nPublisher: ic8tem\nAuthor: Costantino Cerrotta IC8TEM\n'
    'PublisherUrl: https://github.com/ic8tem\nPackageName: YA-GT\nPackageUrl: https://github.com/ic8tem/ya-gt\nLicense: GPL-3.0\n'
    'LicenseUrl: https://github.com/ic8tem/ya-gt/blob/main/LICENSE\nShortDescription: Spot map of a callsign with VOACAP propagation\n'
    'Description: %s\nTags:\n  - ham-radio\n  - pskreporter\n  - ft8\n  - propagation\n  - voacap\nManifestType: defaultLocale\nManifestVersion: 1.6.0\n' % (ver, desc))
# --- Scoop (zip portatile; YA-GT.ini, CALL3.TXT e Dati conservati tra un aggiornamento e l'altro)
sc = {'version': ver, 'description': desc, 'homepage': 'https://github.com/ic8tem/ya-gt', 'license': 'GPL-3.0-only',
      'architecture': {'64bit': {'url': R + zipw, 'hash': sha(zipw).lower()}},
      'bin': 'YA-GT.exe', 'shortcuts': [['YA-GT.exe', 'YA-GT']], 'persist': ['Dati', 'YA-GT.ini'],
      'checkver': 'github', 'autoupdate': {'architecture': {
          '64bit': {'url': 'https://github.com/ic8tem/ya-gt/releases/download/v$version/YA-GT-$version-windows-x64-portatile.zip'}}}}
os.makedirs(os.path.join(out, 'scoop'), exist_ok=True)
json.dump(sc, open(os.path.join(out, 'scoop', 'ya-gt.json'), 'w'), indent=4)
# --- Chocolatey (sorgenti del pacchetto: choco pack nella cartella)
c = os.path.join(out, 'chocolatey'); os.makedirs(os.path.join(c, 'tools'), exist_ok=True)
open(os.path.join(c, 'ya-gt.nuspec'), 'w').write('''<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2015/06/nuspec.xsd">
  <metadata>
    <id>ya-gt</id>
    <version>%s</version>
    <title>YA-GT</title>
    <authors>Costantino Cerrotta IC8TEM</authors>
    <owners>IC8TEM</owners>
    <projectUrl>https://github.com/ic8tem/ya-gt</projectUrl>
    <licenseUrl>https://github.com/ic8tem/ya-gt/blob/main/LICENSE</licenseUrl>
    <requireLicenseAcceptance>false</requireLicenseAcceptance>
    <projectSourceUrl>https://github.com/ic8tem/ya-gt</projectSourceUrl>
    <tags>ya-gt ham-radio pskreporter ft8 propagation voacap</tags>
    <summary>Spot map of a callsign with VOACAP propagation</summary>
    <description>%s</description>
  </metadata>
  <files><file src="tools\\**" target="tools" /></files>
</package>
''' % (ver, desc))
open(os.path.join(c, 'tools', 'chocolateyinstall.ps1'), 'w').write('''$ErrorActionPreference = 'Stop'
$args = @{
  packageName    = 'ya-gt'
  fileType       = 'exe'
  url64bit       = '%s%s'
  checksum64     = '%s'
  checksumType64 = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}
Install-ChocolateyPackage @args
''' % (R, setup, sha(setup)))
print('descrizioni scritte in', out)
