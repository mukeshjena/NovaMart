# Opens one window per port-forward. Close a window to close that port.
$forwards = @(
    @('svc/gateway', '5000:8080'), @('svc/angular', '4201:80'),
    @('svc/react', '5174:80'), @('svc/rabbitmq', '15672:15672'))
foreach ($f in $forwards) {
    Start-Process cmd -ArgumentList "/k kubectl -n novamart port-forward $($f[0]) $($f[1])"
}
Write-Host 'Gateway http://localhost:5000  Angular http://localhost:4201  React http://localhost:5174  RabbitMQ http://localhost:15672'
