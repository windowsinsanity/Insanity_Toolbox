param([string[]]$Tags=@(git tag --list))
$ErrorActionPreference='Stop'
$versions=@(foreach($tag in $Tags){
 if($tag -cmatch '^v\.?([0-9]{1,4})\.([0-5])(?:\.0)?$'){
  [version]::new([int]$Matches[1],[int]$Matches[2])
 }
})
$current=$versions|Sort-Object -Descending|Select-Object -First 1
if(!$current){$current=[version]'1.0'}
if($current.Minor -lt 5){return "v$($current.Major).$($current.Minor+1)"}
if($current.Major -eq 1){return 'v2.1'}
"v$($current.Major+1).0"
