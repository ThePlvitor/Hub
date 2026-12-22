; Instalador do Hub. Instala só para o usuário atual, sem pedir administrador.
Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"

!define CHAVE "Software\Microsoft\Windows\CurrentVersion\Uninstall\Hub"

Name "Hub"
OutFile "..\saida\Instalar-Hub.exe"
RequestExecutionLevel user
SetCompressor /SOLID lzma
InstallDirRegKey HKCU "Software\Hub" "Pasta"
VIProductVersion "${VERSAO}.0"
VIAddVersionKey "ProductName" "Hub"
VIAddVersionKey "FileDescription" "Instalador do Hub"
VIAddVersionKey "FileVersion" "${VERSAO}"
VIAddVersionKey "LegalCopyright" ""

!define MUI_ICON "..\src\Recursos\hub.ico"
!define MUI_UNICON "..\src\Recursos\hub.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\Hub.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Hub agora"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE ConferirPasta
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"

Function .onInit
  ; Vazio quer dizer que não há instalação anterior nem /D= na linha de comando.
  ${If} $INSTDIR == ""
    System::Call 'kernel32::GetDriveTypeW(w "D:\") i .r0'
    ${If} $0 == 3 ; disco fixo
      StrCpy $INSTDIR "D:\Programas\Hub"
    ${Else}
      StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Hub"
    ${EndIf}
  ${EndIf}
FunctionEnd

Function ConferirPasta
  ; O Hub guarda os aplicativos na própria pasta, então precisa poder gravar nela.
  ClearErrors
  CreateDirectory "$INSTDIR"
  FileOpen $0 "$INSTDIR\teste.tmp" w
  ${If} ${Errors}
    MessageBox MB_ICONEXCLAMATION "Não consigo gravar em $INSTDIR. Escolha outra pasta."
    Abort
  ${EndIf}
  FileClose $0
  Delete "$INSTDIR\teste.tmp"
FunctionEnd

Section
  ${If} ${FileExists} "$INSTDIR\Hub.exe"
    DetailPrint "Fechando o Hub..."
    ExecWait '"$INSTDIR\Hub.exe" --sair'
  ${EndIf}
  SetOutPath "$INSTDIR"
  File "..\saida\win-x64\*.*"
  CreateDirectory "$INSTDIR\Apps"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  CreateShortcut "$SMPROGRAMS\Hub.lnk" "$INSTDIR\Hub.exe"
  CreateShortcut "$DESKTOP\Hub.lnk" "$INSTDIR\Hub.exe"

  WriteRegStr HKCU "Software\Hub" "Pasta" "$INSTDIR"
  WriteRegStr HKCU "${CHAVE}" "DisplayName" "Hub"
  WriteRegStr HKCU "${CHAVE}" "DisplayVersion" "${VERSAO}"
  WriteRegStr HKCU "${CHAVE}" "DisplayIcon" "$INSTDIR\Hub.exe"
  WriteRegStr HKCU "${CHAVE}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${CHAVE}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegDWORD HKCU "${CHAVE}" "NoModify" 1
  WriteRegDWORD HKCU "${CHAVE}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  ExecWait '"$INSTDIR\Hub.exe" --sair'
  Delete "$INSTDIR\Hub.exe"
  Delete "$INSTDIR\*.dll"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir /r "$INSTDIR\Dados"
  Delete "$SMPROGRAMS\Hub.lnk"
  Delete "$DESKTOP\Hub.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Hub"
  DeleteRegKey HKCU "${CHAVE}"
  DeleteRegKey HKCU "Software\Hub"

  ; Só some se estiver vazia. Com aplicativos dentro, fica, porque guarda os dados da pessoa.
  RMDir "$INSTDIR\Apps"
  ${If} ${FileExists} "$INSTDIR\Apps\*.*"
    MessageBox MB_OK|MB_ICONINFORMATION "Seus aplicativos e os dados deles continuam em $INSTDIR\Apps. Se não quiser mais, apague essa pasta." /SD IDOK
  ${EndIf}
  RMDir "$INSTDIR"
SectionEnd
