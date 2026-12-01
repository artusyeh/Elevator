param(
 [string]$Target = 'F:/桌面文件/Elevator/Assets/Apartment/Textures',
 [string]$Only,
 [datetime]$FirstNight = '2017-11-13'
)
Add-Type -AssemblyName System.Drawing
$font = New-Object System.Drawing.Font('Microsoft YaHei',28)
$notebookTitle = New-Object System.Drawing.Font('Microsoft YaHei',26)
$small = New-Object System.Drawing.Font('Microsoft YaHei',18)
$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(65,60,43))
function ConvertTo-FullWidthNumber([string]$text) {
 return [regex]::Replace($text, '[0-9]', { param($match) [string][char](0xff10 + [int]$match.Value) })
}
$inspectionDate = ConvertTo-FullWidthNumber ($FirstNight.AddDays(-3).ToString('yyyy年M月d日'))
$logDate = ConvertTo-FullWidthNumber ($FirstNight.ToString('MM／dd'))
$calendarTitle = ConvertTo-FullWidthNumber ($FirstNight.ToString('yyyy年　MM月'))
$docs = @{
'Building Notices' = @('青葉荘　掲示板','お知らせ','共用廊下に物を置かないでください。','ごみ収集日：火・金曜日　午前８時まで','夜１０時以降はお静かにお願いします。','設備の故障は管理室までご連絡ください。','防犯カメラ作動中','管理室　受付時間　９：００～１８：００');
'Inspection Certificate' = @('昇降機 定期検査済証','青葉荘　乗用エレベーター','定員　６名　　積載量　４５０kg','使用階　１階 ～ ６階',"点検日　$inspectionDate",'異常を感じた場合は使用を中止し、','管理室へ連絡してください。','緊急連絡先　管理室');
'Maintenance Log' = @('青葉荘　設備管理日誌','日付　　 点検項目　　　　 確認',"${logDate}　照明・共用廊下　 済","${logDate}　給水設備　　　　 済","${logDate}　エレベーター　　 済",'','備考：３階の蛍光灯を交換する。','担当者　＿＿＿＿＿＿＿＿＿＿');
'Calendar' = @($calendarTitle);
'Building Plan' = @('青葉荘　共用部案内図','１階　管理室・郵便受け・エントランス','２階 ～ ６階　住戸・共用廊下','','［ 階段 ］　　［ 共用廊下 ］　［ 昇降機 ］','','非常時は階段を使用してください。')
}
foreach($name in $docs.Keys){
 if($Only -and $name -ne $Only){continue}
 $bmp = New-Object System.Drawing.Bitmap(900,1100)
 $g = [System.Drawing.Graphics]::FromImage($bmp)
 $g.Clear([System.Drawing.Color]::FromArgb(190,180,145))
 $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
 $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(104,95,67),3)
 $g.DrawRectangle($pen,25,25,850,1050)
 $line = 0
 $heading = if($name -eq 'Maintenance Log'){$notebookTitle}else{$font}
 foreach($text in $docs[$name]){$g.DrawString($text,$(if($line -eq 0){$heading}else{$small}),$brush,55,(65+$line*85));$line++}
 if($name -eq 'Calendar'){
  $format = [System.Drawing.StringFormat]::new()
  $format.Alignment = 'Center'
  $weekday = '日','月','火','水','木','金','土'
  $first = $FirstNight.AddDays(1 - $FirstNight.Day)
  for($column=0;$column -lt 7;$column++){
   $cell=[System.Drawing.RectangleF]::new((55 + $column*112),160,112,62)
   $g.DrawString($weekday[$column],$small,$brush,$cell,$format)
  }
  $g.DrawLine($pen,55,214,839,214)
  $count=[datetime]::DaysInMonth($first.Year,$first.Month)
  for($day=1;$day -le $count;$day++){
   $index=[int]$first.DayOfWeek + $day - 1
   $column=$index % 7
   $row=[math]::Floor($index / 7)
   $cell=[System.Drawing.RectangleF]::new((55 + $column*112),(239 + $row*85),112,62)
   $g.DrawString([string]$day,$small,$brush,$cell,$format)
  }
  $weeks=[math]::Ceiling(([int]$first.DayOfWeek + $count) / 7)
  for($week=0;$week -lt $weeks;$week++){
   $ruleY=299 + $week*85
   $g.DrawLine($pen,55,$ruleY,839,$ruleY)
  }
  $g.DrawString('設備点検　毎月１０日',$small,$brush,55,(247 + $weeks*85))
  $format.Dispose()
 }elseif($name -eq 'Inspection Certificate'){
  for($i=1;$i -lt $docs[$name].Count;$i++){
   $ruleY = 120 + $i*85
   $g.DrawLine($pen,55,$ruleY,845,$ruleY)
  }
 }elseif($name -eq 'Maintenance Log'){
  $notebookRule = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(131,120,88),2)
  for($i=0;$i -lt 8;$i++){
   $ruleY = 192 + $i*85
   $g.DrawLine($notebookRule,55,$ruleY,425,$ruleY)
   $g.DrawLine($notebookRule,475,$ruleY,845,$ruleY)
  }
  $notebookRule.Dispose()
 }else{
  for($i=0;$i -lt 8;$i++){$g.DrawLine($pen,55,165+$i*85,845,165+$i*85)}
 }
 $bmp.Save("$target/$name.png",[System.Drawing.Imaging.ImageFormat]::Png)
 $g.Dispose();$bmp.Dispose();$pen.Dispose()
}
$font.Dispose();$notebookTitle.Dispose();$small.Dispose();$brush.Dispose()
