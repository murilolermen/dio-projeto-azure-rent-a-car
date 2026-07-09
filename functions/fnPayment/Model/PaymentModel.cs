using System;
using System.Collections.Generic;
using System.Text;

namespace fnPayment.Model
{
    internal class PaymentModel
    {
        public Guid id { get {return Guid.NewGuid(); } set; }
        public Guid idPayment { get { return Guid.NewGuid(); } set; }
        public string nome { get; set; }
        public string email { get; set; }
        public string modelo { get; set; }
        public int ano { get; set; }
        public string tempoAluguel { get; set; }
        public DateTime data { get; set; }
        public string Status { get; set; }
        public DateTime? DataAprovacao { get; set; }

    }
}
