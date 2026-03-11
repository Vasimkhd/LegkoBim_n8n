using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Net.Http;
using System.Text;

namespace LegkoBim_Revit_Monitoring
{
    public class App : IExternalApplication
    {
        /// <summary>
        /// Имя пользователя — уходит на сервер и в отчёты
        /// </summary>
        public static string UserName { get; set; }
        /// <summary>
        /// Вызывается при старте Revit, вешаем подписку на изменение документа — так ловим правки в модели
        /// </summary>
        /// <param name="application">Экземпляр Revit</param>
        /// <returns></returns>
        public Result OnStartup(UIControlledApplication application)
        {
            UserName = Environment.UserName;
            // подписываемся на изменение документа
            application.ControlledApplication.DocumentChanged += ChangeDocument;
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication a)
        {
            return Result.Succeeded;
        }
        /// <summary>
        /// Вызывается каждый раз, когда в модели что-то меняют
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ChangeDocument(object sender, DocumentChangedEventArgs e)
        {
            try
            {
                // транзакция завершена — можно смотреть, что поменялось
                if (e.Operation == UndoOperation.TransactionCommitted)
                {
                    // только изменение элементов (добавление/удаление сюда не попадает)
                    if (e.GetModifiedElementIds().Any())
                    {
                        var elementsIds = e.GetModifiedElementIds();
                        var doc = e.GetDocument();
                        foreach (var elementId in elementsIds) 
                        {
                            // если поменяли ось — шлём на сервер имя оси, тип действия и пользователя
                            if (doc.GetElement(elementId) is Grid grid)
                            {
                                var rvtNotifcation = new RvtNotification()
                                {
                                    actionType = "grid-movement",
                                    actionObject = grid.Name,
                                    name = UserName,
                                    projectPath = doc.PathName,
                                };
                                ReportService.SendNotification(rvtNotifcation);
                                break;
                            }
                        }
                        
                    }
                }
            }
            catch (Exception ex) { }
        }
    }
    /// <summary>
    /// Отправка отчётов на веб-сервер (n8n)
    /// </summary>
    internal static class ReportService
    {
        /// <summary>
        /// Адрес вебхука в n8n
        /// </summary>
        private static readonly HttpClient httpClient = new HttpClient
        {
            BaseAddress = new Uri("http://192.168.5.110:5678")
        };
        // флаг: пока идёт одна отправка, следующую не запускаем
        private static bool _isRunning = false;
        public static void SendNotification(RvtNotification notification)
        {
            if (_isRunning) return;

            try
            {
                _isRunning = true;
                var json = JsonConvert.SerializeObject(notification);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = httpClient
                    .PostAsync("/webhook/legkoBim_Revit_Monitoring", content)
                    .GetAwaiter().GetResult();
                var responseContent = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (response.IsSuccessStatusCode)
                {
                    // при желании можно разобрать ответ и писать в лог
                }
                else
                {
                    // сюда стоит добавить логирование ответа сервера
                }
            }
            catch (Exception ex)
            {
                // здесь лучше логировать ex, чтобы потом разбираться
            }
            finally
            {
                _isRunning = false;
            }
        }
    }
    /// <summary>
    /// Данные уведомления: пользователь, путь к проекту, тип действия и объект (например, имя оси)
    /// </summary>
    public class RvtNotification
    {
        public string name { get; set; }
        public string projectPath { get; set; }
        public string actionType { get;set; }
        public string actionObject {  get; set; }
    }
}

