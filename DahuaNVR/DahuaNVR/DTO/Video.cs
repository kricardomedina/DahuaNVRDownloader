using System.Collections.Generic;
using System;

namespace DahuaNVR.DTO;
public class Videos
{
    public string total { set; get; }

    public List<Files> datas { set; get; }


    public class Files
    {
        public string pathGroup { set; get; }
        public string path { set; get; }
        public string filename { set; get; }
        public string mt { set; get; }

        public string filesize { set; get; }
        public DateTime mtDate
        {
            get => COnvertDate(mt);
            //set { mtDate = value; }
        }
        public string DeviceHostName { set; get; }
        public DateTime StarTime { set; get; }
        public DateTime StopTime { set; get; }

        private DateTime COnvertDate(string date)
        {
            DateTime d = DateTime.Now;
            try
            {
                d = DateTime.ParseExact(date, "yyyy/MM/dd HH:mm:ss", null);
            }
            catch (Exception ex)
            {
                try
                {
                    d = DateTime.ParseExact(date, "dd-MM-yyyy HH:mm:ss", null);
                }
                catch (Exception ex2)
                {

                }
            }

            return d;
        }
    }
}