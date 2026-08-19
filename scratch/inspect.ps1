$a = [System.Reflection.Assembly]::LoadFrom('C:\Users\Anh Phan\.nuget\packages\socketioclient\3.1.2\lib\net6.0\SocketIOClient.dll')
$t = $a.GetExportedTypes() | Where-Object { $_.Name -eq 'SocketIO' }
$p = $t.GetProperty('Namespace')
"Namespace CanWrite: $($p.CanWrite)"
"Namespace CanRead: $($p.CanRead)"
